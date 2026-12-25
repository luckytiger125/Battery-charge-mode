export interface ProviderCapabilities {
  providerId: string;
  vendorName: string;
  channelName: string;
  controlKind: 'modes' | 'slider';
  minPercent: number;
  maxPercent: number;
  supportsBiosPassword: boolean;
  requiresSoftwareDaemon: boolean;
  supportsTopUp: boolean;
}

export interface ChargePolicyState {
  available: boolean;
  capabilities: ProviderCapabilities;
  currentMode: string | null;
  options: string[];
  thresholdPercent?: number | null;
  rawValue?: string | null;
  error?: string | null;
}

export interface BatteryInfo {
  present: boolean;
  chargePercent: number;
  isPluggedIn: boolean;
  isCharging: boolean;
  statusText: string;
  voltageV?: number | null;
  healthPercent?: number | null;
  fullChargedCapacityMwh?: number | null;
  designedCapacityMwh?: number | null;
  powerWatts?: number | null;
  cycleCount?: number | null;
}

export interface TaskStatusInfo {
  registered: boolean;
  autoStartEnabled: boolean;
  desktopShortcutExists: boolean;
  taskName: string;
  error?: string | null;
}

export interface AppSettings {
  trayResidentEnabled: boolean;
  topUpActive: boolean;
  topUpRestoreMode?: string | null;
  topUpRestoreThreshold?: number | null;
  softwareTargetPercent: number;
}

export interface AppStateResponse {
  policy: ChargePolicyState;
  battery: BatteryInfo;
  task: TaskStatusInfo;
  settings: AppSettings;
  isAdmin: boolean;
  manufacturer: string;
  exePath: string;
}

export interface ApplyPolicyResult {
  success: boolean;
  verified: boolean;
  returnCode: number;
  needsPassword: boolean;
  state: ChargePolicyState;
  error?: string | null;
}

export interface PolicyMutationResponse {
  result: ApplyPolicyResult;
  battery: BatteryInfo;
  settings: AppSettings;
}

export type ModeCategory = 'health80' | 'smart' | 'full100' | 'unknown';

export interface ModeMeta {
  category: ModeCategory;
  title: string;
  shortTitle: string;
  badge: string;
  description: string;
  accentHex: string;
  glowBg: string;
  borderActive: string;
  badgeClass: string;
}

export function getModeMeta(modeValue: string, thresholdPercent?: number | null): ModeMeta {
  switch (modeValue) {
    case 'Maximize Battery Health Management':
      return {
        category: 'health80',
        title: '长期插电 · 限制 80%',
        shortTitle: '限制 80%',
        badge: '护电池',
        description: '长期插电或当作台式机使用，减缓电芯老化',
        accentHex: '#60A5FA',
        glowBg: 'from-blue-500/14 via-indigo-500/6 to-transparent',
        borderActive: 'border-blue-400/40',
        badgeClass: 'bg-blue-500/15 text-blue-300 border-blue-400/25',
      };
    case 'Let HP Manage My Battery Health':
    case 'Let HP Manage My Battery Charging':
      return {
        category: 'smart',
        title: 'HP 智能管理',
        shortTitle: 'HP 智能管理',
        badge: '日常推荐',
        description: '由 HP BIOS 结合温度与插电习惯动态调节上限',
        accentHex: '#34D399',
        glowBg: 'from-emerald-500/14 via-teal-500/6 to-transparent',
        borderActive: 'border-emerald-400/40',
        badgeClass: 'bg-emerald-500/15 text-emerald-300 border-emerald-400/25',
      };
    case 'Minimize Battery Health Management':
    case 'Maximize My Battery Duration':
      return {
        category: 'full100',
        title: '外出使用 · 充满 100%',
        shortTitle: '充满 100%',
        badge: '满续航',
        description: '外出携带前切换，解除限制以充满 100% 电量',
        accentHex: '#FBBF24',
        glowBg: 'from-amber-500/14 via-orange-500/6 to-transparent',
        borderActive: 'border-amber-400/40',
        badgeClass: 'bg-amber-500/15 text-amber-300 border-amber-400/25',
      };
    case 'Lenovo Conservation Mode':
      return {
        category: 'health80',
        title: 'Lenovo 电池养护模式',
        shortTitle: '养护模式',
        badge: '护电池',
        description: '由主板 EC 限制充电上限（约 60%–80%），适合长期插电',
        accentHex: '#60A5FA',
        glowBg: 'from-blue-500/14 via-indigo-500/6 to-transparent',
        borderActive: 'border-blue-400/40',
        badgeClass: 'bg-blue-500/15 text-blue-300 border-blue-400/25',
      };
    case 'Lenovo Full Charge':
      return {
        category: 'full100',
        title: '充满 100%（正常模式）',
        shortTitle: '充满 100%',
        badge: '满续航',
        description: '关闭养护模式，允许电池充至 100%',
        accentHex: '#FBBF24',
        glowBg: 'from-amber-500/14 via-orange-500/6 to-transparent',
        borderActive: 'border-amber-400/40',
        badgeClass: 'bg-amber-500/15 text-amber-300 border-amber-400/25',
      };
    default: {
      if (thresholdPercent != null) {
        if (thresholdPercent >= 95) {
          return {
            category: 'full100',
            title: `充满 ${thresholdPercent}%`,
            shortTitle: `上限 ${thresholdPercent}%`,
            badge: '满续航',
            description: '解除充电限制，适合外出携带',
            accentHex: '#FBBF24',
            glowBg: 'from-amber-500/14 via-orange-500/6 to-transparent',
            borderActive: 'border-amber-400/40',
            badgeClass: 'bg-amber-500/15 text-amber-300 border-amber-400/25',
          };
        }
        return {
          category: 'health80',
          title: `限制上限 ${thresholdPercent}%`,
          shortTitle: `限制 ${thresholdPercent}%`,
          badge: thresholdPercent <= 65 ? '深度护电' : '护电池',
          description: `达到 ${thresholdPercent}% 时停止充电，保护电芯寿命`,
          accentHex: '#60A5FA',
          glowBg: 'from-blue-500/14 via-indigo-500/6 to-transparent',
          borderActive: 'border-blue-400/40',
          badgeClass: 'bg-blue-500/15 text-blue-300 border-blue-400/25',
        };
      }

      return {
        category: 'unknown',
        title: modeValue || '充电策略',
        shortTitle: modeValue || '未读取',
        badge: 'BIOS',
        description: '主板固件充电策略',
        accentHex: '#A78BFA',
        glowBg: 'from-violet-500/14 via-purple-500/6 to-transparent',
        borderActive: 'border-violet-400/40',
        badgeClass: 'bg-violet-500/15 text-violet-300 border-violet-400/25',
      };
    }
  }
}
