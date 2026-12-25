import { useEffect, useState } from 'react';
import { Loader2 } from 'lucide-react';
import { motion } from 'motion/react';

interface ThresholdSliderProps {
  value: number;
  min: number;
  max: number;
  isWriting: boolean;
  disabled: boolean;
  requiresDaemon: boolean;
  onChangeCommit: (percent: number) => void;
}

const PRESETS = [
  { percent: 60, label: '60%', desc: '长期插电' },
  { percent: 80, label: '80%', desc: '平衡护电' },
  { percent: 100, label: '100%', desc: '外出满充' },
];

export function ThresholdSlider({
  value,
  min,
  max,
  isWriting,
  disabled,
  requiresDaemon,
  onChangeCommit,
}: ThresholdSliderProps) {
  const [draft, setDraft] = useState(value);

  useEffect(() => {
    setDraft(value);
  }, [value]);

  const ratio = ((draft - min) / Math.max(1, max - min)) * 100;
  const accent = draft >= 95 ? '#FBBF24' : '#60A5FA';

  return (
    <section
      aria-label="充电上限滑块"
      className="flex shrink-0 flex-col gap-3 rounded-xl border border-white/[0.075] bg-[#12141A]/90 p-3.5"
    >
      <div className="flex items-center justify-between">
        <div>
          <span className="text-[12px] font-medium text-white/85">自定义充电上限</span>
          {requiresDaemon && (
            <p className="mt-0.5 text-[10.5px] text-white/40">
              EC 软守护模式 · 建议配合下方「轻量托盘常驻」使用
            </p>
          )}
        </div>
        <div className="flex items-center gap-1.5">
          {isWriting && <Loader2 className="h-3.5 w-3.5 animate-spin text-blue-300" />}
          <span
            className="tabular-nums text-lg font-semibold tracking-tight"
            style={{ color: accent }}
          >
            {draft}%
          </span>
        </div>
      </div>

      {/* Preset capsules */}
      <div className="grid grid-cols-3 gap-1.5">
        {PRESETS.filter((p) => p.percent >= min && p.percent <= max).map((preset) => {
          const active = draft === preset.percent;
          return (
            <motion.button
              key={preset.percent}
              type="button"
              disabled={disabled || isWriting}
              whileTap={disabled || isWriting ? undefined : { scale: 0.97 }}
              onClick={() => {
                setDraft(preset.percent);
                onChangeCommit(preset.percent);
              }}
              className={`relative flex flex-col items-center rounded-lg border py-2 transition-colors ${
                active
                  ? 'border-blue-400/40 text-white'
                  : 'border-white/[0.06] bg-white/[0.02] text-white/60 hover:border-white/[0.12] hover:text-white/90'
              }`}
            >
              {active && (
                <motion.div
                  layoutId="slider-preset-pill"
                  transition={{ type: 'spring', stiffness: 460, damping: 34 }}
                  className="pointer-events-none absolute inset-0 rounded-lg bg-blue-500/15"
                />
              )}
              <span className="relative tabular-nums text-[13px] font-semibold">
                {preset.label}
              </span>
              <span className="relative text-[10px] text-white/45">{preset.desc}</span>
            </motion.button>
          );
        })}
      </div>

      {/* Tactile range slider */}
      <div className="relative pt-1 pb-0.5">
        <div className="relative h-2 w-full rounded-full bg-white/[0.07]">
          <motion.div
            animate={{ width: `${ratio}%`, backgroundColor: accent }}
            transition={{ type: 'spring', stiffness: 320, damping: 30 }}
            className="h-full rounded-full"
            style={{ boxShadow: `0 0 12px ${accent}55` }}
          />
          <input
            type="range"
            min={min}
            max={max}
            step={5}
            value={draft}
            disabled={disabled || isWriting}
            onChange={(e) => setDraft(Number(e.target.value))}
            onPointerUp={() => {
              if (draft !== value) onChangeCommit(draft);
            }}
            onKeyUp={() => {
              if (draft !== value) onChangeCommit(draft);
            }}
            aria-label="充电上限百分比"
            className="absolute inset-0 h-full w-full cursor-pointer opacity-0 disabled:cursor-not-allowed"
          />
          <motion.div
            animate={{ left: `${ratio}%` }}
            transition={{ type: 'spring', stiffness: 420, damping: 32 }}
            className="pointer-events-none absolute top-1/2 h-4 w-4 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-white bg-[#0B0C0F] shadow-[0_0_10px_rgba(255,255,255,0.45)]"
          />
        </div>
        <div className="mt-2 flex justify-between text-[10px] tabular-nums text-white/30">
          <span>{min}%</span>
          <span>每格 5% · 松手即写入</span>
          <span>{max}%</span>
        </div>
      </div>
    </section>
  );
}
