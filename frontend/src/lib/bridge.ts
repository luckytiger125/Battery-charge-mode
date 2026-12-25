import type {
  AppStateResponse,
  BatteryInfo,
  SetModeResponse,
  TaskStatusInfo,
} from '../types/battery';

interface WebView2Bridge {
  postMessage: (message: unknown) => void;
  addEventListener: (
    type: 'message',
    listener: (event: { data: unknown }) => void
  ) => void;
}

declare global {
  interface Window {
    chrome?: {
      webview?: WebView2Bridge;
    };
  }
}

interface PendingCall {
  resolve: (value: unknown) => void;
  reject: (reason?: unknown) => void;
}

const pending = new Map<string, PendingCall>();
let initialized = false;
let callCounter = 0;

export function isWebViewHost(): boolean {
  return Boolean(window.chrome?.webview);
}

function ensureListener() {
  if (initialized || !window.chrome?.webview) return;
  initialized = true;
  window.chrome.webview.addEventListener('message', (event) => {
    const data =
      typeof event.data === 'string'
        ? JSON.parse(event.data)
        : (event.data as { id?: string; ok?: boolean; data?: unknown; error?: string });

    if (!data?.id) return;
    const entry = pending.get(data.id);
    if (!entry) return;
    pending.delete(data.id);

    if (data.ok) {
      entry.resolve(data.data);
    } else {
      entry.reject(new Error(data.error || '未知错误'));
    }
  });
}

function invokeHost<T>(action: string, payload?: Record<string, unknown>): Promise<T> {
  ensureListener();
  const webview = window.chrome?.webview;
  if (!webview) {
    return mockInvoke<T>(action, payload);
  }

  const id = `req_${++callCounter}_${Date.now()}`;
  return new Promise<T>((resolve, reject) => {
    pending.set(id, {
      resolve: resolve as (v: unknown) => void,
      reject,
    });
    webview.postMessage({ id, action, payload });
  });
}

// --- Browser Preview Mock State (used only when opened outside WebView2) ---
let mockCurrent = 'Maximize Battery Health Management';
let mockTask: TaskStatusInfo = {
  registered: false,
  autoStartEnabled: false,
  desktopShortcutExists: false,
  taskName: 'HPBatteryChargeMode',
  error: null,
};

const mockOptions = [
  'Maximize Battery Health Management',
  'Let HP Manage My Battery Health',
  'Minimize Battery Health Management',
];

const mockBattery: BatteryInfo = {
  present: true,
  chargePercent: 78,
  isPluggedIn: true,
  isCharging: true,
  statusText: '正在充电',
  voltageV: 12.55,
  healthPercent: 94,
  fullChargedCapacityMwh: 52640,
  designedCapacityMwh: 56000,
  powerWatts: 18.4,
  cycleCount: 62,
};

async function mockInvoke<T>(
  action: string,
  payload?: Record<string, unknown>
): Promise<T> {
  await new Promise((r) => setTimeout(r, action === 'setMode' ? 420 : 120));

  switch (action) {
    case 'getState':
      return {
        bios: { available: true, current: mockCurrent, options: mockOptions, error: null },
        battery: mockBattery,
        task: mockTask,
        isAdmin: true,
        exePath: 'D:\\code\\program\\battry\\desktop\\bin\\BatteryChargeMode.exe',
      } as T;
    case 'getBattery':
      return mockBattery as T;
    case 'setMode': {
      const val = String(payload?.value ?? mockCurrent);
      mockCurrent = val;
      return {
        result: {
          success: true,
          verified: true,
          returnCode: 0,
          current: mockCurrent,
          options: mockOptions,
          error: null,
        },
        battery: mockBattery,
      } as T;
    }
    case 'configureTask': {
      const enabled = Boolean(payload?.enabled);
      const autoStart = Boolean(payload?.autoStart);
      const createShortcut = payload?.createShortcut !== false;
      mockTask = {
        ...mockTask,
        registered: enabled,
        autoStartEnabled: enabled && autoStart,
        desktopShortcutExists: enabled ? createShortcut || mockTask.desktopShortcutExists : mockTask.desktopShortcutExists,
        error: null,
      };
      return mockTask as T;
    }
    default:
      return { done: true } as T;
  }
}

export const bridge = {
  getState: () => invokeHost<AppStateResponse>('getState'),
  getBattery: () => invokeHost<BatteryInfo>('getBattery'),
  setMode: (value: string, password?: string) =>
    invokeHost<SetModeResponse>('setMode', { value, password }),
  configureTask: (enabled: boolean, autoStart: boolean, createShortcut = true) =>
    invokeHost<TaskStatusInfo>('configureTask', { enabled, autoStart, createShortcut }),
  windowDrag: () => {
    if (isWebViewHost()) {
      void invokeHost('windowDrag');
    }
  },
  windowMinimize: () => invokeHost('windowMinimize'),
  windowClose: () => invokeHost('windowClose'),
};
