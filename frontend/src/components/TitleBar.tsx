import { RefreshCw, Minus, X, SlidersHorizontal } from 'lucide-react';
import { motion } from 'motion/react';
import { bridge, isWebViewHost } from '../lib/bridge';

interface TitleBarProps {
  accentHex: string;
  channelName: string;
  isAdmin: boolean;
  isRefreshing: boolean;
  onRefresh: () => void;
  onTogglePreviewKind?: () => void;
}

export function TitleBar({
  accentHex,
  channelName,
  isAdmin,
  isRefreshing,
  onRefresh,
  onTogglePreviewKind,
}: TitleBarProps) {
  const isPreview = !isWebViewHost();

  const handleMouseDown = (e: React.MouseEvent<HTMLDivElement>) => {
    if (e.button !== 0) return;
    if ((e.target as HTMLElement).closest('button')) return;
    bridge.windowDrag();
  };

  return (
    <header
      onMouseDown={handleMouseDown}
      className="flex shrink-0 items-center justify-between px-4 pt-3.5 pb-2.5 cursor-grab active:cursor-grabbing select-none"
    >
      <div className="flex min-w-0 items-center gap-2">
        <span className="relative flex h-2.5 w-2.5 shrink-0 items-center justify-center">
          <motion.span
            animate={{ backgroundColor: accentHex, boxShadow: `0 0 10px ${accentHex}` }}
            transition={{ duration: 0.35 }}
            className="h-2 w-2 rounded-full"
          />
        </span>
        <span className="whitespace-nowrap text-[13px] font-semibold tracking-tight text-white/90">
          电池充电模式
        </span>
        <span className="shrink-0 whitespace-nowrap rounded-full border border-white/[0.08] bg-white/[0.04] px-2 py-0.5 text-[10px] font-medium tracking-wide text-white/55">
          {isAdmin ? channelName : '受限'}
        </span>
      </div>

      <div className="flex items-center gap-1">
        {isPreview && onTogglePreviewKind && (
          <button
            type="button"
            onClick={onTogglePreviewKind}
            title="切换预览形态（离散模式 / 自由滑块）"
            className="mr-0.5 flex h-7 items-center gap-1 rounded-lg border border-white/[0.08] bg-white/[0.04] px-2 text-[10px] text-white/60 transition-colors hover:bg-white/[0.09] hover:text-white"
          >
            <SlidersHorizontal className="h-3 w-3" />
            <span>切换形态</span>
          </button>
        )}
        <button
          type="button"
          onClick={onRefresh}
          disabled={isRefreshing}
          title="刷新状态"
          aria-label="刷新状态"
          className="flex h-7 w-7 items-center justify-center rounded-lg text-white/45 transition-colors hover:bg-white/[0.07] hover:text-white/90 active:scale-95 disabled:opacity-40"
        >
          <RefreshCw
            className={`h-3.5 w-3.5 transition-transform duration-500 ${
              isRefreshing ? 'animate-spin' : ''
            }`}
          />
        </button>
        <button
          type="button"
          onClick={() => void bridge.windowMinimize()}
          title="最小化"
          aria-label="最小化"
          className="flex h-7 w-7 items-center justify-center rounded-lg text-white/45 transition-colors hover:bg-white/[0.07] hover:text-white/90 active:scale-95"
        >
          <Minus className="h-3.5 w-3.5" />
        </button>
        <button
          type="button"
          onClick={() => void bridge.windowClose()}
          title="关闭"
          aria-label="关闭"
          className="flex h-7 w-7 items-center justify-center rounded-lg text-white/45 transition-colors hover:bg-rose-500/20 hover:text-rose-300 active:scale-95"
        >
          <X className="h-3.5 w-3.5" />
        </button>
      </div>
    </header>
  );
}
