import { Flame, ArrowUpRight, X, Loader2 } from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';

interface TopUpBannerProps {
  visible: boolean;
  active: boolean;
  busy: boolean;
  disabled: boolean;
  onStart: () => void;
  onCancel: () => void;
}

export function TopUpBanner({
  visible,
  active,
  busy,
  disabled,
  onStart,
  onCancel,
}: TopUpBannerProps) {
  return (
    <AnimatePresence initial={false}>
      {visible && (
        <motion.div
          key={active ? 'topup-active' : 'topup-idle'}
          initial={{ opacity: 0, y: -4 }}
          animate={{ opacity: 1, y: 0 }}
          exit={{ opacity: 0, y: -4 }}
          transition={{ duration: 0.22, ease: [0.22, 1, 0.36, 1] }}
          className="shrink-0"
        >
          {active ? (
            <div className="flex items-center justify-between gap-2 rounded-xl border border-amber-400/35 bg-gradient-to-r from-amber-500/15 via-orange-500/10 to-transparent px-3.5 py-2.5">
              <div className="flex min-w-0 items-center gap-2.5">
                <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-amber-500/20 text-amber-300">
                  {busy ? (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  ) : (
                    <Flame className="h-3.5 w-3.5" />
                  )}
                </div>
                <div className="min-w-0">
                  <div className="truncate text-[12px] font-medium text-amber-100">
                    单次充满 100% 进行中
                  </div>
                  <div className="truncate text-[10.5px] text-amber-200/70">
                    充满后将自动切回原保护策略
                  </div>
                </div>
              </div>
              <motion.button
                type="button"
                whileTap={{ scale: 0.95 }}
                disabled={busy || disabled}
                onClick={onCancel}
                className="flex shrink-0 items-center gap-1 rounded-lg border border-amber-300/30 bg-amber-500/15 px-2.5 py-1 text-[11px] font-medium text-amber-100 transition-colors hover:bg-amber-500/25 disabled:opacity-45"
              >
                <X className="h-3 w-3" />
                <span>取消</span>
              </motion.button>
            </div>
          ) : (
            <motion.button
              type="button"
              whileHover={busy || disabled ? undefined : { y: -1 }}
              whileTap={busy || disabled ? undefined : { scale: 0.985 }}
              disabled={busy || disabled}
              onClick={onStart}
              className="group flex w-full items-center justify-between gap-2 rounded-xl border border-white/[0.07] bg-[#12141A]/85 px-3.5 py-2.5 text-left transition-colors hover:border-amber-400/30 hover:bg-amber-500/[0.06] disabled:cursor-not-allowed disabled:opacity-45"
            >
              <div className="flex min-w-0 items-center gap-2.5">
                <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg border border-white/[0.06] bg-white/[0.04] text-amber-300/80 transition-colors group-hover:border-amber-400/25 group-hover:bg-amber-500/15 group-hover:text-amber-300">
                  {busy ? (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  ) : (
                    <Flame className="h-3.5 w-3.5" />
                  )}
                </div>
                <div className="min-w-0">
                  <div className="truncate text-[12px] font-medium text-white/85 group-hover:text-white">
                    临时外出 · 单次充满 100%
                  </div>
                  <div className="truncate text-[10.5px] text-white/40">
                    本次充满后自动恢复原上限，不怕忘记切回
                  </div>
                </div>
              </div>
              <ArrowUpRight className="h-3.5 w-3.5 shrink-0 text-white/35 transition-transform group-hover:translate-x-0.5 group-hover:-translate-y-0.5 group-hover:text-amber-300" />
            </motion.button>
          )}
        </motion.div>
      )}
    </AnimatePresence>
  );
}
