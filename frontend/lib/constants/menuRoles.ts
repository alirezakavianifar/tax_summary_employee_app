import type { RoleDto } from '@/lib/api/roles'

export interface MenuRoleDef {
  key: string
  label: string
  shortLabel: string
  colorClass: string
  activeClass: string
}

export const ALL_GENERAL_ROLES = [
  'Admin',
  'DirectorGeneral',
  'Treasury',
  'OfficeHead',
  'GroupHead',
  'Expert',
  'ITSpecialist',
  'Manager',
  'Employee',
]

const ROLE_STYLE_MAP: Record<string, { shortLabel?: string; colorClass: string; activeClass: string }> = {
  directorgeneral: {
    shortLabel: 'مدیر کل',
    colorClass: 'bg-indigo-50 text-indigo-700 border-indigo-200',
    activeClass: 'bg-indigo-50 text-indigo-700 border-indigo-300 shadow-xs hover:bg-indigo-100',
  },
  treasury: {
    shortLabel: 'ذیحساب',
    colorClass: 'bg-emerald-50 text-emerald-700 border-emerald-200',
    activeClass: 'bg-emerald-50 text-emerald-700 border-emerald-300 shadow-xs hover:bg-emerald-100',
  },
  officehead: {
    shortLabel: 'رئیس اداره',
    colorClass: 'bg-purple-50 text-purple-700 border-purple-200',
    activeClass: 'bg-purple-50 text-purple-700 border-purple-300 shadow-xs hover:bg-purple-100',
  },
  grouphead: {
    shortLabel: 'رئیس گروه',
    colorClass: 'bg-amber-50 text-amber-700 border-amber-200',
    activeClass: 'bg-amber-50 text-amber-700 border-amber-300 shadow-xs hover:bg-amber-100',
  },
  expert: {
    shortLabel: 'کارشناس',
    colorClass: 'bg-blue-50 text-blue-700 border-blue-200',
    activeClass: 'bg-blue-50 text-blue-700 border-blue-300 shadow-xs hover:bg-blue-100',
  },
  itspecialist: {
    shortLabel: 'فناوری',
    colorClass: 'bg-teal-50 text-teal-700 border-teal-200',
    activeClass: 'bg-teal-50 text-teal-700 border-teal-300 shadow-xs hover:bg-teal-100',
  },
  manager: {
    shortLabel: 'معاونت / مدیر',
    colorClass: 'bg-sky-50 text-sky-700 border-sky-200',
    activeClass: 'bg-sky-50 text-sky-700 border-sky-300 shadow-xs hover:bg-sky-100',
  },
  employee: {
    shortLabel: 'کارمند',
    colorClass: 'bg-slate-100 text-slate-700 border-slate-200',
    activeClass: 'bg-slate-100 text-slate-800 border-slate-300 shadow-xs hover:bg-slate-200',
  },
}

const CUSTOM_ROLE_PALETTE = [
  {
    colorClass: 'bg-rose-50 text-rose-700 border-rose-200',
    activeClass: 'bg-rose-50 text-rose-700 border-rose-300 shadow-xs hover:bg-rose-100',
  },
  {
    colorClass: 'bg-cyan-50 text-cyan-700 border-cyan-200',
    activeClass: 'bg-cyan-50 text-cyan-700 border-cyan-300 shadow-xs hover:bg-cyan-100',
  },
  {
    colorClass: 'bg-violet-50 text-violet-700 border-violet-200',
    activeClass: 'bg-violet-50 text-violet-700 border-violet-300 shadow-xs hover:bg-violet-100',
  },
  {
    colorClass: 'bg-lime-50 text-lime-700 border-lime-200',
    activeClass: 'bg-lime-50 text-lime-700 border-lime-300 shadow-xs hover:bg-lime-100',
  },
]

export const ORGANIZATIONAL_ROLES: MenuRoleDef[] = [
  {
    key: 'DirectorGeneral',
    label: 'مدیر کل امور مالیاتی',
    shortLabel: 'مدیر کل',
    ...ROLE_STYLE_MAP.directorgeneral,
  },
  {
    key: 'Treasury',
    label: 'ذیحساب',
    shortLabel: 'ذیحساب',
    ...ROLE_STYLE_MAP.treasury,
  },
  {
    key: 'OfficeHead',
    label: 'رئیس اداره امور مالیاتی',
    shortLabel: 'رئیس اداره',
    ...ROLE_STYLE_MAP.officehead,
  },
  {
    key: 'GroupHead',
    label: 'رئیس گروه مالیاتی',
    shortLabel: 'رئیس گروه',
    ...ROLE_STYLE_MAP.grouphead,
  },
  {
    key: 'Expert',
    label: 'کارشناس (ممیز مالیاتی)',
    shortLabel: 'کارشناس',
    ...ROLE_STYLE_MAP.expert,
  },
  {
    key: 'ITSpecialist',
    label: 'کارشناس فناوری اطلاعات',
    shortLabel: 'فناوری',
    ...ROLE_STYLE_MAP.itspecialist,
  },
  {
    key: 'Manager',
    label: 'معاونت / مدیر',
    shortLabel: 'معاونت / مدیر',
    ...ROLE_STYLE_MAP.manager,
  },
  {
    key: 'Employee',
    label: 'کارمند',
    shortLabel: 'کارمند',
    ...ROLE_STYLE_MAP.employee,
  },
]

export function mapRolesToMenuRoleDefs(roles: RoleDto[]): MenuRoleDef[] {
  let customIdx = 0
  return [...roles]
    .filter((r) => r.isActive && r.name.toLowerCase() !== 'admin')
    .sort((a, b) => a.displayOrder - b.displayOrder || a.name.localeCompare(b.name))
    .map((role) => {
      const style = ROLE_STYLE_MAP[role.name.toLowerCase()]
      if (style) {
        return {
          key: role.name,
          label: role.title,
          shortLabel: style.shortLabel || role.title,
          colorClass: style.colorClass,
          activeClass: style.activeClass,
        }
      }
      const palette = CUSTOM_ROLE_PALETTE[customIdx % CUSTOM_ROLE_PALETTE.length]
      customIdx += 1
      return {
        key: role.name,
        label: role.title,
        shortLabel: role.title,
        colorClass: palette.colorClass,
        activeClass: palette.activeClass,
      }
    })
}

export type RolePreset = 'all' | 'managers' | 'experts' | 'admin'

export function getPresetRoles(preset: RolePreset, availableGeneralRoles?: string[]): string[] {
  const pool =
    availableGeneralRoles && availableGeneralRoles.length > 0
      ? availableGeneralRoles
      : ALL_GENERAL_ROLES

  if (preset === 'all') {
    return sanitizeRolesSelection(pool)
  }
  if (preset === 'managers') {
    const managerKeys = new Set(['admin', 'directorgeneral', 'officehead', 'grouphead', 'manager'])
    return sanitizeRolesSelection(pool.filter((r) => managerKeys.has(r.toLowerCase())))
  }
  if (preset === 'experts') {
    const expertKeys = new Set(['admin', 'expert', 'itspecialist', 'employee'])
    return sanitizeRolesSelection(pool.filter((r) => expertKeys.has(r.toLowerCase())))
  }
  return ['Admin']
}

export function sanitizeRolesSelection(roles: string[]): string[] {
  const seen = new Set<string>()
  const next: string[] = []
  for (const r of roles) {
    const trimmed = r.trim()
    if (!trimmed) continue
    const lower = trimmed.toLowerCase()
    if (!seen.has(lower)) {
      seen.add(lower)
      next.push(trimmed)
    }
  }
  if (!seen.has('admin')) {
    next.unshift('Admin')
  }
  return next
}

export function toggleRoleSelection(currentRoles: string[], roleKey: string): string[] {
  const exists = currentRoles.some((r) => r.toLowerCase() === roleKey.toLowerCase())
  const next = exists
    ? currentRoles.filter((r) => r.toLowerCase() !== roleKey.toLowerCase())
    : [...currentRoles, roleKey]
  return sanitizeRolesSelection(next)
}

export function getRoleLabel(role: string, dynamicRoles?: MenuRoleDef[], adminTitle?: string): string {
  const lower = role.toLowerCase()
  if (lower === 'admin') return adminTitle || 'مدیر ارشد سامانه'

  if (dynamicRoles && dynamicRoles.length > 0) {
    const matched = dynamicRoles.find((r) => r.key.toLowerCase() === lower)
    if (matched) return matched.label
  }

  switch (lower) {
    case 'directorgeneral':
      return 'مدیر کل امور مالیاتی'
    case 'treasury':
      return 'ذیحساب'
    case 'officehead':
      return 'رئیس اداره امور مالیاتی'
    case 'grouphead':
      return 'رئیس گروه مالیاتی'
    case 'expert':
      return 'کارشناس (ممیز مالیاتی)'
    case 'itspecialist':
      return 'کارشناس فناوری اطلاعات'
    case 'manager':
      return 'معاونت / مدیر'
    case 'employee':
      return 'کارمند'
    default:
      return role
  }
}
