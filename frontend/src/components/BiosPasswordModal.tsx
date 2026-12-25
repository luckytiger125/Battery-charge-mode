import { useEffect, useRef, useState } from 'react';
import { Lock, X } from 'lucide-react';
import { AnimatePresence, motion } from 'motion/react';

interface BiosPasswordModalProps {
  open: boolean;
  onCancel: () => void;
  onSubmit: (password: string) => void;
}

export function BiosPasswordModal({
  open,
  onCancel,
  onSubmit,
}: BiosPasswordModalProps) {
  const [password, setPassword] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (open) {
      setPassword('');
      window.setTimeout(() => inputRef.current?.focus(), 60);
    }
  }, [open]);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!password) return;
    onSubmit(password);
  };

  return (
    <AnimatePresence>
      {open && (
        <motion.div
          key="bios-pwd-backdrop"
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          exit={{ opacity: 0 }}
          transition={{ duration: 0.18 }}
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm"
        >
          <motion.form
            onSubmit={handleSubmit}
            initial={{ opacity: 0, scale: 0.94, y: 8 }}
            animate={{ opacity: 1, scale: 1, y: 0 }}
            exit={{ opacity: 0, scale: 0.95, y: 6 }}
            transition={{ type: 'spring', stiffness: 420, damping: 32 }}
            className="w-full max-w-[340px] rounded-2xl border border-white/[0.12] bg-[#141720] p-4 shadow-2xl"
          >
            <div className="flex items-start justify-between gap-2">
              <div className="flex items-center gap-2">
                <div className="flex h-8 w-8 items-center justify-center rounded-lg border border-amber-400/25 bg-amber-500/15 text-amber-300">
                  <Lock className="h-4 w-4" />
                </div>
                <div>
                  <h2 className="text-[13.5px] font-semibold text-white">
                    需要 BIOS 管理员密码
                  </h2>
                  <p className="text-[11px] text-white/45">
                    仅在本次内存中透传校验，不会保存到磁盘
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={onCancel}
                aria-label="关闭"
                className="flex h-6 w-6 items-center justify-center rounded-md text-white/40 hover:bg-white/[0.08] hover:text-white"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>

            <input
              ref={inputRef}
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="输入 BIOS Administrator Password"
              className="mt-3.5 w-full rounded-xl border border-white/[0.12] bg-[#0B0C0F] px-3 py-2 text-[12.5px] text-white placeholder:text-white/30 focus:border-blue-400/60 focus:outline-none"
            />

            <div className="mt-3.5 flex items-center justify-end gap-2">
              <button
                type="button"
                onClick={onCancel}
                className="rounded-lg border border-white/[0.08] bg-white/[0.04] px-3 py-1.5 text-[11.5px] font-medium text-white/70 transition-colors hover:bg-white/[0.08] hover:text-white"
              >
                取消
              </button>
              <button
                type="submit"
                disabled={!password}
                className="rounded-lg bg-blue-500 px-3.5 py-1.5 text-[11.5px] font-medium text-white transition-colors hover:bg-blue-400 disabled:opacity-40"
              >
                确认写入
              </button>
            </div>
          </motion.form>
        </motion.div>
      )}
    </AnimatePresence>
  );
}
