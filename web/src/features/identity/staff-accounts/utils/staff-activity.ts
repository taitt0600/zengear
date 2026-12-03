import {
  ActivityAction,
  ActivityArea,
  ActivityScope,
  type ActivitySearchRequest,
} from '@/lib/api/generated/model'

// The filters of the activity card of SCR-STF-03 (STF-13, DEC-134 (2), DEC-158): days of Vietnam (`yyyy-MM-dd`) in the
// URL, so that a link keeps them, and instants in the request; the API checks them again (R-SEC-17).

/** The events of one page, the API's default (DEC-134 (2)). */
const ACTIVITY_PAGE_SIZE = 50
/** The longest range one search covers, both ends included (DEC-134 (2)). */
export const MAX_RANGE_DAYS = 92
const DEFAULT_RANGE_DAYS = 30

export interface ActivityFilters {
  /** The first day, included. */
  from: string
  /** The last day, included. */
  to: string
  action?: ActivityAction
  area?: ActivityArea
  scope: ActivityScope
}

const DAY_MS = 86_400_000
const DAY_PATTERN = /^\d{4}-\d{2}-\d{2}$/

const utc = (day: string) => {
  const [year, month, date] = day.split('-').map(Number)
  return Date.UTC(year, month - 1, date)
}

const dayOf = (time: number) => new Date(time).toISOString().slice(0, 10)

/** Whether `value` is a day that exists, written `yyyy-MM-dd`. */
const isDay = (value: string | null): value is string =>
  !!value && DAY_PATTERN.test(value) && dayOf(utc(value)) === value

/** The day `days` after `day` (before it when negative). */
export function addDays(day: string, days: number): string {
  return dayOf(utc(day) + days * DAY_MS)
}

/** Whether a range from `from` to `to`, both included, is one the API takes: in order, at most 92 days. */
export function rangeAllowed(from: string, to: string): boolean {
  const days = (utc(to) - utc(from)) / DAY_MS + 1
  return days >= 1 && days <= MAX_RANGE_DAYS
}

/** The last 30 days to `today`, every action, area and scope. */
export function defaultFilters(today: string): ActivityFilters {
  return { from: addDays(today, 1 - DEFAULT_RANGE_DAYS), to: today, scope: ActivityScope.all }
}

const oneOf = <T extends string>(values: Record<string, T>, value: string | null): T | undefined =>
  Object.values(values).find((known) => known === value)

/** The filters of the URL; a value the API would refuse is dropped for its default, a range as a whole. */
export function parseFilters(params: Pick<URLSearchParams, 'get'>, today: string): ActivityFilters {
  const fallback = defaultFilters(today)
  const from = params.get('from')
  const to = params.get('to')
  const range = isDay(from) && isDay(to) && rangeAllowed(from, to) ? { from, to } : fallback
  const action = oneOf(ActivityAction, params.get('action'))
  const area = oneOf(ActivityArea, params.get('area'))
  return {
    from: range.from,
    to: range.to,
    ...(action && { action }),
    ...(area && { area }),
    scope: oneOf(ActivityScope, params.get('scope')) ?? fallback.scope,
  }
}

/** The start of `day` in Vietnam (UTC+7, no daylight saving), as an instant. */
const vietnamStart = (day: string) => new Date(`${day}T00:00:00+07:00`).toISOString()

/** The body of the first page: the start of the first day and of the day after the last, in Vietnam. */
export function searchBody(filters: ActivityFilters): ActivitySearchRequest {
  return {
    from: vietnamStart(filters.from),
    to: vietnamStart(addDays(filters.to, 1)),
    actions: filters.action ? [filters.action] : null,
    areas: filters.area ? [filters.area] : null,
    scope: filters.scope,
    pageSize: ACTIVITY_PAGE_SIZE,
  }
}

/** The query of the URL: only what differs from the default, so that the page without a query shows the default. */
export function filtersQuery(filters: ActivityFilters, today: string): string {
  const fallback = defaultFilters(today)
  const query = new URLSearchParams()
  if (filters.from !== fallback.from || filters.to !== fallback.to) {
    query.set('from', filters.from)
    query.set('to', filters.to)
  }
  if (filters.action) query.set('action', filters.action)
  if (filters.area) query.set('area', filters.area)
  if (filters.scope !== fallback.scope) query.set('scope', filters.scope)
  return query.toString()
}

/** How many filters differ from the default, for "Bộ lọc ({count})": the range counts once. */
export function activeFilterCount(filters: ActivityFilters, today: string): number {
  const fallback = defaultFilters(today)
  return [
    filters.from !== fallback.from || filters.to !== fallback.to,
    !!filters.action,
    !!filters.area,
    filters.scope !== fallback.scope,
  ].filter(Boolean).length
}

/** The message of each action, under `staff.account.activity`; STF-12 adds its own. */
export const ACTION_KEYS = {
  'auth.sign_in': 'actions.authSignIn',
  'account.name_changed': 'actions.accountNameChanged',
  'account.password_changed': 'actions.accountPasswordChanged',
  'staff.created': 'actions.staffCreated',
  'staff.approved': 'actions.staffApproved',
  'staff.rejected': 'actions.staffRejected',
  'staff.withdrawn': 'actions.staffWithdrawn',
  'staff.disabled': 'actions.staffDisabled',
  'staff.restored': 'actions.staffRestored',
  'staff.updated': 'actions.staffUpdated',
  'staff.roles_changed': 'actions.staffRolesChanged',
  'role.created': 'actions.roleCreated',
  'role.updated': 'actions.roleUpdated',
  'role.deleted': 'actions.roleDeleted',
} as const satisfies Record<ActivityAction, string>

/** The message of each area, the group of its actions (DEC-158 (4)). */
export const AREA_KEYS = {
  auth: 'areas.auth',
  account: 'areas.account',
  staff: 'areas.staff',
  role: 'areas.role',
} as const satisfies Record<ActivityArea, string>
