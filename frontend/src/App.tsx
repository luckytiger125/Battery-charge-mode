import { useCallback, useEffect, useRef, useState } from 'react';
import { bridge } from './lib/bridge';
import {
  getModeMeta,
  type AppStateResponse,
} from './types/battery';
import { TitleBar } from './components/TitleBar';
import { BatteryHero } from './components/BatteryHero';
import { ModeSelector } from './components/ModeSelector';
import { StatusPill, type PillStatus } from './components/StatusPill';
import { QuickSettingsDrawer } from './components/QuickSettingsDrawer';

const IDLE_TIP: PillStatus = {
  kind: 'idle',
  message: '切换立即生效；电量高于 80% 时需拔电消耗后降至上限',
};

export default function App() {
  const [state, setState] = useState<AppStateResponse | null>(null);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [writingTarget, setWritingTarget] = useState<string | null>(null);
  const [pill, setPill] = useState<PillStatus>(IDLE_TIP);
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
      if (!data.bios.available && data.bios.error) {
        setPill({ kind: 'error', message: data.bios.error });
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

    // Poll battery telemetry gently every 10s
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
        void bridge.windowClose();
      }
    };
    window.addEventListener('keydown', onKeyDown);

    return () => {
      window.clearInterval(interval);
      window.removeEventListener('keydown', onKeyDown);
      if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    };
  }, [loadAll]);

  const handleSelectMode = async (biosValue: string) => {
    if (!state || writingTarget) return;
    if (state.bios.current?.toLowerCase() === biosValue.toLowerCase()) {
      setPill({
        kind: 'success',
        message: `当前已是「${getModeMeta(biosValue).shortTitle}」`,
      });
      scheduleIdleReset(2200);
      return;
    }

    if (resetTimerRef.current) window.clearTimeout(resetTimerRef.current);
    setWritingTarget(biosValue);
    setPill({
      kind: 'writing',
      message: `正在写入 BIOS：${getModeMeta(biosValue).shortTitle}...`,
    });

    try {
      const { result, battery } = await bridge.setMode(biosValue);
      setState((prev) =>
        prev
          ? {
              ...prev,
              battery,
              bios: {
                ...prev.bios,
                current: result.current ?? prev.bios.current,
                options: result.options.length > 0 ? result.options : prev.bios.options,
              },
            }
          : prev
      );

      if (result.success && result.verified) {
        setPill({
          kind: 'success',
          message: `已切换并回读校验：${getModeMeta(biosValue).shortTitle}`,
        });
        scheduleIdleReset(3500);
      } else if (result.success) {
        setPill({
          kind: 'error',
          message: result.error || 'BIOS 返回成功，但回读未匹配，请刷新确认',
        });
      } else {
        setPill({
          kind: 'error',
          message: result.error || `写入失败（返回码 ${result.returnCode}）`,
        });
      }
    } catch (err) {
      setPill({
        kind: 'error',
        message: err instanceof Error ? err.message : '切换失败',
      });
    } finally {
      setWritingTarget(null);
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

  const activeMeta = getModeMeta(state?.bios.current ?? '');

  return (
    <div className="flex h-full w-full flex-col bg-[#0B0C0F] text-[#F4F5F7] ring-1 ring-inset ring-white/[0.08]">
      <TitleBar
        accentHex={activeMeta.accentHex}
        isAdmin={state?.isAdmin ?? true}
        isRefreshing={isRefreshing}
        onRefresh={() => void loadAll(false)}
      />

      <main className="thin-scroll flex flex-1 flex-col gap-3 overflow-y-auto px-4 pb-4">
        {state ? (
          <>
            <BatteryHero battery={state.battery} modeMeta={activeMeta} />

            {state.bios.available && state.bios.options.length > 0 ? (
              <ModeSelector
                options={state.bios.options}
                current={state.bios.current}
                writingTarget={writingTarget}
                disabled={!state.isAdmin}
                onSelect={(val) => void handleSelectMode(val)}
              />
            ) : (
              <div className="rounded-xl border border-rose-500/25 bg-rose-500/10 p-4 text-xs text-rose-200">
                <p className="font-medium">无法读取 HP BIOS 电池充电策略</p>
                <p className="mt-1 text-rose-200/75">
                  {state.bios.error || '请确认以管理员身份运行，且当前设备为支持 Battery Health Manager 的 HP 笔记本。'}
                </p>
              </div>
            )}

            <StatusPill status={pill} />

            <QuickSettingsDrawer
              task={state.task}
              battery={state.battery}
              bios={state.bios}
              isAdmin={state.isAdmin}
              onConfigureTask={handleConfigureTask}
            />
          </>
        ) : (
          <div className="flex flex-1 flex-col gap-3 pt-2">
            <div className="h-[136px] animate-pulse rounded-2xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
            <div className="h-[66px] animate-pulse rounded-xl border border-white/[0.06] bg-[#12141A]" />
          </div>
        )}
      </main>
    </div>
  );
}
