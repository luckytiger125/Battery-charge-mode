export interface BiosState {
  available: boolean;
  current: string | null;
  options: string[];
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

export interface AppStateResponse {
  bios: BiosState;
  battery: BatteryInfo;
  task: TaskStatusInfo;
  isAdmin: boolean;
  exePath: string;
}

export interface SetModeResult {
  success: boolean;
  verified: boolean;
  returnCode: number;
  current: string | null;
  options: string[];
  error?: string | null;
}

export interface SetModeResponse {
  result: SetModeResult;
  battery: BatteryInfo;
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

export function getModeMeta(biosValue: string): ModeMeta {
  switch (biosValue) {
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
    default:
      return {
        category: 'unknown',
        title: biosValue,
        shortTitle: biosValue,
        badge: 'BIOS 选项',
        description: 'HP BIOS 自定义充电策略',
        accentHex: '#A78BFA',
        glowBg: 'from-violet-500/14 via-purple-500/6 to-transparent',
        borderActive: 'border-violet-400/40',
        badgeClass: 'bg-violet-500/15 text-violet-300 border-violet-400/25',
      };
  }
}
