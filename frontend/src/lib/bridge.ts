import type {
  AppSettings,
  AppStateResponse,
  BatteryInfo,
  ChargePolicyState,
  PolicyMutationResponse,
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

// --- Browser Preview Mock State (for local UI & animation testing) ---
let mockControlKind: 'modes' | 'slider' = 'modes';
let mockCurrent = 'Maximize Battery Health Management';
let mockThreshold = 80;
let mockSettings: AppSettings = {
  trayResidentEnabled: false,
  topUpActive: false,
  topUpRestoreMode: null,
  topUpRestoreThreshold: null,
  softwareTargetPercent: 80,
};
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

function buildMockPolicy(): ChargePolicyState {
  if (mockControlKind === 'slider') {
    return {
      available: true,
      capabilities: {
        providerId: 'asus-atk-wmi',
        vendorName: 'ASUS / HP EC',
        channelName: 'EC 滑块',
        controlKind: 'slider',
        minPercent: 40,
        maxPercent: 100,
        supportsBiosPassword: false,
        requiresSoftwareDaemon: false,
        supportsTopUp: true,
      },
      currentMode: `${mockThreshold}%`,
      options: ['60%', '80%', '100%'],
      thresholdPercent: mockThreshold,
      rawValue: `EC Limit ${mockThreshold}%`,
      error: null,
    };
  }

  const inferred =
    mockCurrent === 'Maximize Battery Health Management'
      ? 80
      : mockCurrent === 'Minimize Battery Health Management'
        ? 100
        : null;

  return {
    available: true,
    capabilities: {
      providerId: 'hp-commercial-bios',
      vendorName: 'HP',
      channelName: 'HP BIOS',
      controlKind: 'modes',
      minPercent: 80,
      maxPercent: 100,
      supportsBiosPassword: true,
      requiresSoftwareDaemon: false,
      supportsTopUp: true,
    },
    currentMode: mockCurrent,
    options: mockOptions,
    thresholdPercent: inferred,
    rawValue: mockCurrent,
    error: null,
  };
}

export function toggleMockControlKind() {
  mockControlKind = mockControlKind === 'modes' ? 'slider' : 'modes';
}

async function mockInvoke<T>(
  action: string,
  payload?: Record<string, unknown>
): Promise<T> {
  await new Promise((r) => setTimeout(r, action === 'setMode' || action === 'setThreshold' ? 320 : 100));

  switch (action) {
    case 'getState':
      return {
        policy: buildMockPolicy(),
        battery: mockBattery,
        task: mockTask,
        settings: mockSettings,
        isAdmin: true,
        manufacturer: 'HP',
        exePath: 'D:\\code\\program\\battry\\dist\\BatteryChargeMode.exe',
      } as T;
    case 'getBattery':
      return mockBattery as T;
    case 'setMode': {
      const val = String(payload?.value ?? mockCurrent);
      mockCurrent = val;
      mockSettings = { ...mockSettings, topUpActive: false, topUpRestoreMode: null };
      return {
        result: {
          success: true,
          verified: true,
          returnCode: 0,
          needsPassword: false,
          state: buildMockPolicy(),
          error: null,
        },
        battery: mockBattery,
        settings: mockSettings,
      } as T;
    }
    case 'setThreshold': {
      const pct = Number(payload?.percent ?? 80);
      mockThreshold = Math.max(40, Math.min(100, pct));
      mockSettings = {
        ...mockSettings,
        softwareTargetPercent: mockThreshold,
        topUpActive: false,
        topUpRestoreThreshold: null,
      };
      return {
        result: {
          success: true,
          verified: true,
          returnCode: 0,
          needsPassword: false,
          state: buildMockPolicy(),
          error: null,
        },
        battery: mockBattery,
        settings: mockSettings,
      } as T;
    }
    case 'startTopUp': {
      mockSettings = {
        ...mockSettings,
        topUpActive: true,
        topUpRestoreMode: mockCurrent,
        topUpRestoreThreshold: mockThreshold,
      };
      mockCurrent = 'Minimize Battery Health Management';
      mockThreshold = 100;
      return {
        result: {
          success: true,
          verified: true,
          returnCode: 0,
          needsPassword: false,
          state: buildMockPolicy(),
          error: null,
        },
        battery: mockBattery,
        settings: mockSettings,
      } as T;
    }
    case 'cancelTopUp': {
      if (mockSettings.topUpRestoreMode) mockCurrent = mockSettings.topUpRestoreMode;
      if (mockSettings.topUpRestoreThreshold) mockThreshold = mockSettings.topUpRestoreThreshold;
      mockSettings = {
        ...mockSettings,
        topUpActive: false,
        topUpRestoreMode: null,
        topUpRestoreThreshold: null,
      };
      return {
        result: {
          success: true,
          verified: true,
          returnCode: 0,
          needsPassword: false,
          state: buildMockPolicy(),
          error: null,
        },
        battery: mockBattery,
        settings: mockSettings,
      } as T;
    }
    case 'setTrayResident': {
      mockSettings = { ...mockSettings, trayResidentEnabled: Boolean(payload?.enabled) };
      return mockSettings as T;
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
    invokeHost<PolicyMutationResponse>('setMode', { value, password }),
  setThreshold: (percent: number, password?: string) =>
    invokeHost<PolicyMutationResponse>('setThreshold', { percent, password }),
  startTopUp: (password?: string) =>
    invokeHost<PolicyMutationResponse>('startTopUp', { password }),
  cancelTopUp: (password?: string) =>
    invokeHost<PolicyMutationResponse>('cancelTopUp', { password }),
  setTrayResident: (enabled: boolean) =>
    invokeHost<AppSettings>('setTrayResident', { enabled }),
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
