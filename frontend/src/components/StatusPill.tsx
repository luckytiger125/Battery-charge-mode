import { CheckCircle2, AlertCircle, Loader2, Info } from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';

export type PillStatus =
  | { kind: 'idle'; message: string }
  | { kind: 'writing'; message: string }
  | { kind: 'success'; message: string }
  | { kind: 'error'; message: string };

interface StatusPillProps {
  status: PillStatus;
}

export function StatusPill({ status }: StatusPillProps) {
  const palette = {
    idle: 'border-white/[0.07] bg-[#12141A]/80 text-white/50',
    writing: 'border-blue-400/30 bg-blue-500/10 text-blue-200',
    success: 'border-emerald-400/35 bg-emerald-500/12 text-emerald-200',
    error: 'border-rose-400/35 bg-rose-500/12 text-rose-200',
  }[status.kind];

  return (
    <motion.div
      layout
      animate={
        status.kind === 'error'
          ? { x: [0, -4, 4, -3, 3, 0] }
          : { x: 0 }
      }
      transition={{ duration: 0.32 }}
      className={`relative flex shrink-0 min-h-[36px] items-center gap-2 rounded-full border px-3.5 py-1.5 text-[11.5px] transition-colors duration-250 ${palette}`}
    >
      <AnimatePresence mode="wait" initial={false}>
        <motion.div
          key={`${status.kind}:${status.message}`}
          initial={{ opacity: 0, y: 4 }}
          animate={{ opacity: 1, y: 0 }}
          exit={{ opacity: 0, y: -4 }}
          transition={{ duration: 0.18 }}
          className="flex w-full items-center gap-2"
        >
          {status.kind === 'writing' && (
            <Loader2 className="h-3.5 w-3.5 shrink-0 animate-spin text-blue-300" />
          )}
          {status.kind === 'success' && (
            <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-emerald-400" />
          )}
          {status.kind === 'error' && (
            <AlertCircle className="h-3.5 w-3.5 shrink-0 text-rose-400" />
          )}
          {status.kind === 'idle' && (
            <Info className="h-3.5 w-3.5 shrink-0 text-white/35" />
          )}
          <span className="truncate">{status.message}</span>
        </motion.div>
      </AnimatePresence>
    </motion.div>
  );
}
