import { ShieldCheck, Sparkles, BatteryCharging, Check, Loader2, Cpu } from 'lucide-react';
import { motion } from 'motion/react';
import { getModeMeta, type ModeCategory } from '../types/battery';

interface ModeSelectorProps {
  options: string[];
  current: string | null;
  writingTarget: string | null;
  disabled: boolean;
  onSelect: (biosValue: string) => void;
}

function ModeIcon({ category, active }: { category: ModeCategory; active: boolean }) {
  const cls = `h-4 w-4 transition-colors duration-200 ${
    active ? 'text-white' : 'text-white/55'
  }`;
  switch (category) {
    case 'health80':
      return <ShieldCheck className={cls} />;
    case 'smart':
      return <Sparkles className={cls} />;
    case 'full100':
      return <BatteryCharging className={cls} />;
    default:
      return <Cpu className={cls} />;
  }
}

export function ModeSelector({
  options,
  current,
  writingTarget,
  disabled,
  onSelect,
}: ModeSelectorProps) {
  return (
    <section aria-label="充电模式选择" role="radiogroup" className="flex shrink-0 flex-col gap-2">
      <div className="flex items-center justify-between px-1">
        <span className="text-[11px] font-medium tracking-wide text-white/45">
          充电策略
        </span>
        <span className="text-[11px] text-white/30">点击立即写入 BIOS</span>
      </div>

      <div className="flex flex-col gap-2">
        {options.map((opt, index) => {
          const meta = getModeMeta(opt);
          const isActive = current?.toLowerCase() === opt.toLowerCase();
          const isWritingThis = writingTarget === opt;

          return (
            <motion.button
              key={opt}
              type="button"
              role="radio"
              aria-checked={isActive}
              disabled={disabled || Boolean(writingTarget)}
              initial={{ opacity: 0, y: 10 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{
                duration: 0.32,
                delay: 0.04 * index,
                ease: [0.22, 1, 0.36, 1],
              }}
              whileHover={disabled || writingTarget ? undefined : { y: -1 }}
              whileTap={disabled || writingTarget ? undefined : { scale: 0.985 }}
              onClick={() => onSelect(opt)}
              className={`group relative flex w-full items-center gap-3.5 overflow-hidden rounded-xl border px-3.5 py-3 text-left transition-colors duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/30 disabled:cursor-not-allowed ${
                isActive
                  ? `${meta.borderActive} bg-[#161922]`
                  : 'border-white/[0.065] bg-[#12141A]/90 hover:border-white/[0.13] hover:bg-[#171A22]'
              }`}
            >
              {/* Shared-element sliding luminous highlight (Hex-style spring) */}
              {isActive && (
                <motion.div
                  layoutId="active-mode-surface"
                  transition={{ type: 'spring', stiffness: 430, damping: 34 }}
                  className={`pointer-events-none absolute inset-0 bg-gradient-to-r ${meta.glowBg}`}
                />
              )}

              {/* Left vertical indicator bar */}
              {isActive && (
                <motion.div
                  layoutId="active-mode-bar"
                  transition={{ type: 'spring', stiffness: 460, damping: 34 }}
                  style={{
                    backgroundColor: meta.accentHex,
                    boxShadow: `0 0 12px ${meta.accentHex}`,
                  }}
                  className="pointer-events-none absolute top-2.5 bottom-2.5 left-0 w-[3px] rounded-r-full"
                />
              )}

              {/* Icon tile */}
              <div
                className={`relative flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border transition-colors duration-200 ${
                  isActive
                    ? 'border-white/15 bg-white/[0.08]'
                    : 'border-white/[0.06] bg-white/[0.03] group-hover:bg-white/[0.06]'
                }`}
              >
                <ModeIcon category={meta.category} active={isActive} />
              </div>

              {/* Copy */}
              <div className="relative min-w-0 flex-1">
                <div className="flex items-center gap-2">
                  <span
                    className={`truncate text-[13.5px] font-medium tracking-tight transition-colors ${
                      isActive ? 'text-white' : 'text-white/85 group-hover:text-white'
                    }`}
                  >
                    {meta.title}
                  </span>
                  <span
                    className={`shrink-0 rounded-md border px-1.5 py-0.5 text-[10px] font-medium leading-none ${
                      isActive
                        ? meta.badgeClass
                        : 'border-white/[0.07] bg-white/[0.03] text-white/40'
                    }`}
                  >
                    {meta.badge}
                  </span>
                </div>
                <p className="mt-0.5 truncate text-[11.5px] text-white/45">
                  {meta.description}
                </p>
              </div>

              {/* Right indicator */}
              <div className="relative flex h-5 w-5 shrink-0 items-center justify-center">
                {isWritingThis ? (
                  <Loader2
                    className="h-4 w-4 animate-spin"
                    style={{ color: meta.accentHex }}
                  />
                ) : isActive ? (
                  <motion.div
                    initial={{ scale: 0.5, opacity: 0 }}
                    animate={{ scale: 1, opacity: 1 }}
                    transition={{ type: 'spring', stiffness: 500, damping: 28 }}
                    style={{ backgroundColor: meta.accentHex }}
                    className="flex h-5 w-5 items-center justify-center rounded-full text-[#0B0C0F]"
                  >
                    <Check className="h-3 w-3 stroke-[3]" />
                  </motion.div>
                ) : (
                  <span className="h-4 w-4 rounded-full border border-white/15 transition-colors group-hover:border-white/30" />
                )}
              </div>
            </motion.button>
          );
        })}
      </div>
    </section>
  );
}
