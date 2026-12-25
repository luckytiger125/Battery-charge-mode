import { Zap, Plug, Battery } from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';
import type { BatteryInfo, ModeMeta } from '../types/battery';

interface BatteryHeroProps {
  battery: BatteryInfo;
  modeMeta: ModeMeta;
}

export function BatteryHero({ battery, modeMeta }: BatteryHeroProps) {
  const show80Cap = modeMeta.category === 'health80';
  const clampedPercent = Math.max(0, Math.min(100, battery.chargePercent));

  return (
    <motion.section
      initial={{ opacity: 0, y: 8 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.35, ease: [0.22, 1, 0.36, 1] }}
      className="relative shrink-0 overflow-hidden rounded-2xl border border-white/[0.08] bg-[#12141A] p-4 shadow-[inset_0_1px_0_rgba(255,255,255,0.05)]"
    >
      {/* Dynamic subtle ambient top glow matching active mode */}
      <motion.div
        aria-hidden="true"
        animate={{
          background: `radial-gradient(120% 90% at 50% -20%, ${modeMeta.accentHex}24 0%, transparent 72%)`,
        }}
        transition={{ duration: 0.5 }}
        className="pointer-events-none absolute inset-0"
      />

      <div className="relative flex items-end justify-between gap-3">
        <div>
          <div className="flex items-center gap-2 text-[11px] font-medium text-white/50">
            {battery.isCharging ? (
              <Zap className="h-3.5 w-3.5 text-emerald-400" />
            ) : battery.isPluggedIn ? (
              <Plug className="h-3.5 w-3.5 text-sky-400" />
            ) : (
              <Battery className="h-3.5 w-3.5 text-white/50" />
            )}
            <span>{battery.statusText}</span>
          </div>

          <div className="mt-1 flex items-baseline gap-1">
            <span className="tabular-nums text-[40px] font-semibold leading-none tracking-tight text-white">
              {battery.present ? clampedPercent : '--'}
            </span>
            <span className="text-lg font-medium text-white/45">%</span>
          </div>
        </div>

        <div className="flex flex-col items-end gap-1.5 pb-0.5">
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] font-medium transition-colors duration-300 ${modeMeta.badgeClass}`}
          >
            <span
              className="h-1.5 w-1.5 rounded-full"
              style={{ backgroundColor: modeMeta.accentHex }}
            />
            {modeMeta.shortTitle}
          </span>

          <div className="flex items-center gap-2 text-[11px] tabular-nums text-white/45">
            {battery.powerWatts != null && (
              <span>
                {battery.powerWatts > 0 ? `+${battery.powerWatts}` : battery.powerWatts} W
              </span>
            )}
            {battery.voltageV != null && <span>{battery.voltageV.toFixed(2)} V</span>}
            {battery.healthPercent != null && (
              <span>健康 {battery.healthPercent}%</span>
            )}
          </div>
        </div>
      </div>

      {/* Precision Energy Bar */}
      <div className="relative mt-4 pt-1">
        <div className="relative h-2.5 w-full overflow-hidden rounded-full bg-white/[0.06] ring-1 ring-inset ring-white/[0.05]">
          <motion.div
            initial={{ width: 0 }}
            animate={{
              width: `${clampedPercent}%`,
              backgroundColor: modeMeta.accentHex,
            }}
            transition={{ type: 'spring', stiffness: 190, damping: 26 }}
            className="relative h-full rounded-full"
            style={{
              boxShadow: `0 0 14px ${modeMeta.accentHex}66`,
            }}
          >
            {battery.isCharging && (
              <div
                aria-hidden="true"
                className="charging-shimmer absolute inset-y-0 w-1/2 bg-gradient-to-r from-transparent via-white/45 to-transparent"
              />
            )}
          </motion.div>

          {/* 80% threshold marker inside the bar */}
          <AnimatePresence>
            {show80Cap && (
              <motion.div
                key="cap-line"
                initial={{ opacity: 0, scaleY: 0.4 }}
                animate={{ opacity: 1, scaleY: 1 }}
                exit={{ opacity: 0, scaleY: 0.4 }}
                transition={{ type: 'spring', stiffness: 400, damping: 28 }}
                style={{ left: '80%' }}
                className="pointer-events-none absolute top-0 bottom-0 w-[2px] -translate-x-1/2 bg-white/90 shadow-[0_0_8px_rgba(255,255,255,0.9)]"
              />
            )}
          </AnimatePresence>
        </div>

        {/* Scale ticks */}
        <div className="mt-1.5 flex items-center justify-between text-[10px] tabular-nums text-white/30">
          <span>0%</span>
          <div className="relative flex-1">
            <AnimatePresence>
              {show80Cap && (
                <motion.span
                  key="cap-label"
                  initial={{ opacity: 0, y: -3 }}
                  animate={{ opacity: 1, y: 0 }}
                  exit={{ opacity: 0, y: -3 }}
                  transition={{ type: 'spring', stiffness: 380, damping: 28 }}
                  style={{ left: '80%' }}
                  className="absolute -translate-x-1/2 -top-1.5 font-medium text-blue-300/90 whitespace-nowrap"
                >
                  80% 保护上限
                </motion.span>
              )}
            </AnimatePresence>
          </div>
          <span>100%</span>
        </div>
      </div>
    </motion.section>
  );
}
