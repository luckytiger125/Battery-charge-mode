import { useState } from 'react';
import {
  ChevronDown,
  ShieldOff,
  Power,
  Activity,
  Check,
  Loader2,
} from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';
import type { BatteryInfo, BiosState, TaskStatusInfo } from '../types/battery';

interface QuickSettingsDrawerProps {
  task: TaskStatusInfo;
  battery: BatteryInfo;
  bios: BiosState;
  isAdmin: boolean;
  onConfigureTask: (enabled: boolean, autoStart: boolean) => Promise<void>;
}

function ToggleSwitch({
  checked,
  disabled,
  loading,
  onChange,
}: {
  checked: boolean;
  disabled?: boolean;
  loading?: boolean;
  onChange: () => void;
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      disabled={disabled || loading}
      onClick={onChange}
      className={`relative inline-flex h-5 w-9 shrink-0 items-center rounded-full border transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/30 disabled:opacity-40 ${
        checked
          ? 'border-emerald-400/40 bg-emerald-500/80'
          : 'border-white/12 bg-white/[0.08]'
      }`}
    >
      <motion.span
        animate={{ x: checked ? 18 : 2 }}
        transition={{ type: 'spring', stiffness: 520, damping: 32 }}
        className="flex h-3.5 w-3.5 items-center justify-center rounded-full bg-white shadow-sm"
      >
        {loading && <Loader2 className="h-2.5 w-2.5 animate-spin text-zinc-700" />}
      </motion.span>
    </button>
  );
}

export function QuickSettingsDrawer({
  task,
  battery,
  bios,
  isAdmin,
  onConfigureTask,
}: QuickSettingsDrawerProps) {
  const [open, setOpen] = useState(false);
  const [busyKey, setBusyKey] = useState<'uac' | 'autostart' | null>(null);

  const handleToggleNoUac = async () => {
    setBusyKey('uac');
    try {
      const nextEnabled = !task.registered;
      await onConfigureTask(nextEnabled, nextEnabled ? task.autoStartEnabled : false);
    } finally {
      setBusyKey(null);
    }
  };

  const handleToggleAutoStart = async () => {
    setBusyKey('autostart');
    try {
      const nextAutoStart = !task.autoStartEnabled;
      await onConfigureTask(true, nextAutoStart);
    } finally {
      setBusyKey(null);
    }
  };

  return (
    <section className="shrink-0 rounded-xl border border-white/[0.07] bg-[#12141A]/85 overflow-hidden">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        className="flex w-full items-center justify-between px-3.5 py-2.5 text-left transition-colors hover:bg-white/[0.03]"
      >
        <div className="flex items-center gap-2 text-[12px] font-medium text-white/75">
          <ShieldOff className="h-3.5 w-3.5 text-white/45" />
          <span>免 UAC 启动与电池详情</span>
          {task.registered && (
            <span className="inline-flex items-center gap-1 rounded-full bg-emerald-500/15 px-1.5 py-0.5 text-[10px] font-medium text-emerald-300">
              <Check className="h-2.5 w-2.5" />
              计划任务已开启
            </span>
          )}
        </div>
        <motion.span
          animate={{ rotate: open ? 180 : 0 }}
          transition={{ type: 'spring', stiffness: 360, damping: 28 }}
          className="text-white/40"
        >
          <ChevronDown className="h-4 w-4" />
        </motion.span>
      </button>

      <AnimatePresence initial={false}>
        {open && (
          <motion.div
            key="drawer-body"
            initial={{ height: 0, opacity: 0 }}
            animate={{ height: 'auto', opacity: 1 }}
            exit={{ height: 0, opacity: 0 }}
            transition={{ duration: 0.24, ease: [0.22, 1, 0.36, 1] }}
            className="overflow-hidden border-t border-white/[0.06]"
          >
            <div className="flex flex-col gap-3 p-3.5 text-[11.5px]">
              {/* Task Scheduler No-UAC row */}
              <div className="flex items-center justify-between gap-3">
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5 font-medium text-white/85">
                    <ShieldOff className="h-3.5 w-3.5 text-sky-400" />
                    <span>计划任务免 UAC 启动</span>
                  </div>
                  <p className="mt-0.5 text-[10.5px] text-white/45">
                    注册最高权限任务并生成桌面快捷方式，双击不弹 UAC
                  </p>
                </div>
                <ToggleSwitch
                  checked={task.registered}
                  disabled={!isAdmin}
                  loading={busyKey === 'uac'}
                  onChange={() => void handleToggleNoUac()}
                />
              </div>

              {/* Auto-start on logon row */}
              <div className="flex items-center justify-between gap-3">
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5 font-medium text-white/85">
                    <Power className="h-3.5 w-3.5 text-emerald-400" />
                    <span>开机登录免 UAC 自启</span>
                  </div>
                  <p className="mt-0.5 text-[10.5px] text-white/45">
                    登录 Windows 5 秒后自动拉起（不弹管理员确认框）
                  </p>
                </div>
                <ToggleSwitch
                  checked={task.autoStartEnabled}
                  disabled={!isAdmin}
                  loading={busyKey === 'autostart'}
                  onChange={() => void handleToggleAutoStart()}
                />
              </div>

              {task.error && (
                <p className="rounded-lg border border-rose-500/25 bg-rose-500/10 px-2.5 py-1.5 text-[10.5px] text-rose-300">
                  {task.error}
                </p>
              )}

              {/* Battery & BIOS telemetry */}
              <div className="border-t border-white/[0.06] pt-2.5">
                <div className="mb-2 flex items-center gap-1.5 text-[11px] font-medium text-white/55">
                  <Activity className="h-3 w-3" />
                  <span>硬件遥测</span>
                </div>
                <div className="grid grid-cols-2 gap-1.5 tabular-nums">
                  <div className="rounded-lg bg-white/[0.03] px-2.5 py-1.5">
                    <div className="text-[10px] text-white/40">电池健康度</div>
                    <div className="mt-0.5 font-medium text-white/85">
                      {battery.healthPercent != null ? `${battery.healthPercent}%` : '未知'}
                    </div>
                  </div>
                  <div className="rounded-lg bg-white/[0.03] px-2.5 py-1.5">
                    <div className="text-[10px] text-white/40">满充 / 设计容量</div>
                    <div className="mt-0.5 font-medium text-white/85">
                      {battery.fullChargedCapacityMwh && battery.designedCapacityMwh
                        ? `${Math.round(battery.fullChargedCapacityMwh / 1000)} / ${Math.round(battery.designedCapacityMwh / 1000)} Wh`
                        : '未上报'}
                    </div>
                  </div>
                  {battery.cycleCount != null && (
                    <div className="rounded-lg bg-white/[0.03] px-2.5 py-1.5">
                      <div className="text-[10px] text-white/40">循环次数</div>
                      <div className="mt-0.5 font-medium text-white/85">
                        {battery.cycleCount} 次
                      </div>
                    </div>
                  )}
                  <div className="col-span-2 rounded-lg bg-white/[0.03] px-2.5 py-1.5">
                    <div className="text-[10px] text-white/40">BIOS 原始键值</div>
                    <div className="mt-0.5 truncate font-mono text-[10.5px] text-white/75">
                      {bios.current ?? '未读取'}
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </motion.div>
        )}
      </AnimatePresence>
    </section>
  );
}
