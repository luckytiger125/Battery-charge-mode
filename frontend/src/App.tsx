import { useCallback, useEffect, useRef, useState } from 'react';
import { bridge, toggleMockControlKind } from './lib/bridge';
import {
  getModeMeta,
  type AppStateResponse,
  type PolicyMutationResponse,
} from './types/battery';
import { TitleBar } from './components/TitleBar';
import { BatteryHero } from './components/BatteryHero';
import { ModeSelector } from './components/ModeSelector';
import { ThresholdSlider } from './components/ThresholdSlider';
import { TopUpBanner } from './components/TopUpBanner';
import { StatusPill, type PillStatus } from './components/StatusPill';
import { QuickSettingsDrawer } from './components/QuickSettingsDrawer';
import { BiosPasswordModal } from './components/BiosPasswordModal';

const IDLE_TIP: PillStatus = {
  kind: 'idle',
  message: '切换立即写入固件；电量高于上限时需拔电消耗后降至阈值',
};

type PendingPasswordAction =
  | { type: 'mode'; value: string }
  | { type: 'threshold'; percent: number }
  | { type: 'startTopUp' }
  | { type: 'cancelTopUp' };

export default function App() {
  const [state, setState] = useState<AppStateResponse | null>(null);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [writingTarget, setWritingTarget] = useState<string | null>(null);
  const [topUpBusy, setTopUpBusy] = useState(false);
  const [pill, setPill] = useState<PillStatus>(IDLE_TIP);
  const [pendingPwdAction, setPendingPwdAction] = useState<PendingPasswordAction | null>(null);
  const resetTimerRef = useRef<number | null>(null);

  const scheduleIdleReset = useCallback((ms = 3200) => {
    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    resetTimerRef.current = window.setTimeout(() => {
      setPill(IDLE_TIP);
    }, ms);
  }, []);

  const loadAll = useCallback(async (silent = false) => {
    if (!silent) setIsRefreshing(true);
    try {
      const data = await bridge.getState();
      setState(data);
      if (!data.policy.available && data.policy.error) {
        setPill({ kind: 'error', message: data.policy.error });
      }
    } catch (err) {
      setPill({
        kind: 'error',
        message: err instanceof Error ? err.message : '读取状态失败',
      });
    } finally {
      if (!silent) setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void loadAll(false);

    const interval = window.setInterval(async () => {
      try {
        const battery = await bridge.getBattery();
        setState((prev) => (prev ? { ...prev, battery } : prev));
      } catch {
        // Ignore transient poll errors
      }
    }, 10_000);

    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        if (pendingPwdAction) {
          setPendingPwdAction(null);
        } else {
          void bridge.windowClose();
        }
      }
    };
    window.addEventListener('keydown', onKeyDown);

    return () => {
      window.clearInterval(interval);
      window.removeEventListener('keydown', onKeyDown);
      if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    };
  }, [loadAll, pendingPwdAction]);

  const applyMutationResponse = (
    res: PolicyMutationResponse,
    successText: string,
    retryAction: PendingPasswordAction
  ) => {
    setState((prev) =>
      prev
        ? {
            ...prev,
            policy: res.result.state,
            battery: res.battery,
            settings: res.settings,
          }
        : prev
    );

    if (res.result.needsPassword) {
      setPendingPwdAction(retryAction);
      setPill({ kind: 'error', message: res.result.error || '需要 BIOS 管理员密码' });
      return;
    }

    if (res.result.success && res.result.verified) {
      setPill({ kind: 'success', message: successText });
      scheduleIdleReset(3500);
    } else if (res.result.success) {
      setPill({
        kind: 'error',
        message: res.result.error || '固件返回成功，但回读未匹配，请刷新确认',
      });
    } else {
      setPill({
        kind: 'error',
        message: res.result.error || `写入失败（返回码 ${res.result.returnCode}）`,
      });
    }
  };

  const handleSelectMode = async (modeValue: string, password?: string) => {
    if (!state || writingTarget) return;
    if (!password && !state.settings.topUpActive && state.policy.currentMode?.toLowerCase() === modeValue.toLowerCase()) {
      setPill({
        kind: 'success',
        message: `当前已是「${getModeMeta(modeValue).shortTitle}」`,
      });
      scheduleIdleReset(2200);
      return;
    }

    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    setWritingTarget(modeValue);
    setPill({
      kind: 'writing',
      message: `正在写入固件：${getModeMeta(modeValue).shortTitle}...`,
    });

    try {
      const res = await bridge.setMode(modeValue, password);
      applyMutationResponse(
        res,
        `已切换并回读校验：${getModeMeta(modeValue).shortTitle}`,
        { type: 'mode', value: modeValue }
      );
    } catch (err) {
      setPill({
        kind: 'error',
        message: err instanceof Error ? err.message : '切换失败',
      });
    } finally {
      setWritingTarget(null);
    }
  };

  const handleSetThreshold = async (percent: number, password?: string) => {
    if (!state || writingTarget) return;
    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    setWritingTarget(`${percent}%`);
    setPill({ kind: 'writing', message: `正在写入充电上限 ${percent}%...` });

    try {
      const res = await bridge.setThreshold(percent, password);
      applyMutationResponse(
        res,
        `已设置并校验充电上限：${percent}%`,
        { type: 'threshold', percent }
      );
    } catch (err) {
      setPill({
        kind: 'error',
        message: err instanceof Error ? err.message : '写入上限失败',
      });
    } finally {
      setWritingTarget(null);
    }
  };

  const handleStartTopUp = async (password?: string) => {
    if (!state || topUpBusy || writingTarget) return;
    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    setTopUpBusy(true);
    setPill({ kind: 'writing', message: '正在开启单次充满 100%...' });

    try {
      const res = await bridge.startTopUp(password);
      applyMutationResponse(
        res,
        '已开启单次充满 100%，充满后将自动恢复原上限',
        { type: 'startTopUp' }
      );
    } catch (err) {
      setPill({ kind: 'error', message: err instanceof Error ? err.message : '开启失败' });
    } finally {
      setTopUpBusy(false);
    }
  };

  const handleCancelTopUp = async (password?: string) => {
    if (!state || topUpBusy || writingTarget) return;
    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    setTopUpBusy(true);
    setPill({ kind: 'writing', message: '正在恢复原护电池策略...' });

    try {
      const res = await bridge.cancelTopUp(password);
      applyMutationResponse(
        res,
        '已取消单次充满并恢复原充电策略',
        { type: 'cancelTopUp' }
      );
    } catch (err) {
      setPill({ kind: 'error', message: err instanceof Error ? err.message : '取消失败' });
    } finally {
      setTopUpBusy(false);
    }
  };

  const handlePasswordSubmit = (password: string) => {
    const action = pendingPwdAction;
    setPendingPwdAction(null);
    if (!action) return;

    switch (action.type) {
      case 'mode':
        void handleSelectMode(action.value, password);
        break;
      case 'threshold':
        void handleSetThreshold(action.percent, password);
        break;
      case 'startTopUp':
        void handleStartTopUp(password);
        break;
      case 'cancelTopUp':
        void handleCancelTopUp(password);
        break;
    }
  };

  const handleConfigureTask = async (enabled: boolean, autoStart: boolean) => {
    const updated = await bridge.configureTask(enabled, autoStart, true);
    setState((prev) => (prev ? { ...prev, task: updated } : prev));
    if (updated.error) {
      setPill({ kind: 'error', message: updated.error });
    } else if (enabled) {
      setPill({
        kind: 'success',
        message: autoStart
          ? '已启用免 UAC 计划任务与开机自启，桌面快捷方式已就绪'
          : '已启用免 UAC 计划任务，桌面快捷方式已就绪',
      });
      scheduleIdleReset(4000);
    } else {
      setPill({ kind: 'success', message: '已移除免 UAC 计划任务' });
      scheduleIdleReset(3000);
    }
  };

  const handleToggleTrayResident = async (enabled: boolean) => {
    const updated = await bridge.setTrayResident(enabled);
    setState((prev) => (prev ? { ...prev, settings: updated } : prev));
    setPill({
      kind: 'success',
      message: enabled
        ? '已开启轻量托盘常驻：关闭窗口后自动释放 WebView2 内存'
        : '已切回即开即用弹窗模式：关闭窗口直接退出进程',
    });
    scheduleIdleReset(3600);
  };

  const handleTogglePreviewKind = () => {
    toggleMockControlKind();
    void loadAll(true);
  };

  const activeMeta = getModeMeta(
    state?.policy.currentMode ?? '',
    state?.policy.thresholdPercent
  );

  const isCurrentlyLimited =
    state != null &&
    state.policy.available &&
    (state.policy.thresholdPercent != null
      ? state.policy.thresholdPercent < 95
      : activeMeta.category !== 'full100');

  const showTopUpBanner =
    Boolean(state?.policy.available && state.policy.capabilities.supportsTopUp) &&
    (Boolean(state?.settings.topUpActive) || isCurrentlyLimited);

  return (
    <div className="flex h-full w-full flex-col bg-[#0B0C0F] text-[#F4F5F7] ring-1 ring-inset ring-white/[0.08]">
      <TitleBar
        accentHex={state?.settings.topUpActive ? '#F59E0B' : activeMeta.accentHex}
        channelName={state?.policy.capabilities.channelName ?? 'BIOS'}
        isAdmin={state?.isAdmin ?? true}
        isRefreshing={isRefreshing}
        onRefresh={() => void loadAll(false)}
        onTogglePreviewKind={handleTogglePreviewKind}
      />

      <main className="thin-scroll flex flex-1 flex-col gap-3 overflow-y-auto px-4 pb-4">
        {state ? (
          <>
            <BatteryHero
              battery={state.battery}
              modeMeta={activeMeta}
              thresholdPercent={state.policy.thresholdPercent}
              topUpActive={state.settings.topUpActive}
            />

            {state.policy.available ? (
              state.policy.capabilities.controlKind === 'slider' ? (
                <ThresholdSlider
                  value={state.policy.thresholdPercent ?? 80}
                  min={state.policy.capabilities.minPercent}
                  max={state.policy.capabilities.maxPercent}
                  isWriting={Boolean(writingTarget)}
                  disabled={!state.isAdmin}
                  requiresDaemon={state.policy.capabilities.requiresSoftwareDaemon}
                  onChangeCommit={(pct) => void handleSetThreshold(pct)}
                />
              ) : (
                <ModeSelector
                  options={state.policy.options}
                  current={state.policy.currentMode}
                  writingTarget={writingTarget}
                  disabled={!state.isAdmin}
                  onSelect={(val) => void handleSelectMode(val)}
                />
              )
            ) : (
              <div className="shrink-0 rounded-xl border border-rose-500/25 bg-rose-500/10 p-4 text-xs text-rose-200">
                <p className="font-medium">无法读取设备电池充电策略</p>
                <p className="mt-1 text-rose-200/75">
                  {state.policy.error ||
                    '请确认以管理员身份运行，且当前设备支持 HP / ASUS / Lenovo / Dell 固件充电限制接口。'}
                </p>
              </div>
            )}

            <TopUpBanner
              visible={showTopUpBanner}
              active={state.settings.topUpActive}
              busy={topUpBusy}
              disabled={!state.isAdmin || Boolean(writingTarget)}
              onStart={() => void handleStartTopUp()}
              onCancel={() => void handleCancelTopUp()}
            />

            <StatusPill status={pill} />

            <QuickSettingsDrawer
              task={state.task}
              settings={state.settings}
              battery={state.battery}
              policy={state.policy}
              isAdmin={state.isAdmin}
              onConfigureTask={handleConfigureTask}
              onToggleTrayResident={handleToggleTrayResident}
            />
          </>
        ) : (
          <div className="flex flex-1 flex-col gap-3 pt-2">
            <div className="h-[136px] shrink-0 animate-pulse rounded-2xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] shrink-0 animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] shrink-0 animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] shrink-0 animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
          </div>
        )}
      </main>

      <BiosPasswordModal
        open={pendingPwdAction !== null}
        onCancel={() => setPendingPwdAction(null)}
        onSubmit={handlePasswordSubmit}
      />
    </div>
  );
}
