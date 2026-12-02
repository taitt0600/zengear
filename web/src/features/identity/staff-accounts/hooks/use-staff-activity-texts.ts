'use client'

import { useTranslations } from 'next-intl'
import type { StaffActivityDto, StaffActivityTargetDto } from '@/lib/api/generated/model'
import { ACTION_KEYS, AREA_KEYS } from '../utils/staff-activity'

/**
 * The texts of a row of the activity card (STF-13): the name of its action and area, with a text of their own for a code
 * this web does not know yet (an API newer than the web), and its target as DEC-158 (5) shows it — this account, a name
 * the API sent, a staff account the reader may not see, or what no longer exists.
 */
export function useStaffActivityTexts() {
  const t = useTranslations('staff.account.activity')
  const noValue = useTranslations('staff.list')('noValue')
  const actionKeys: Partial<Record<string, (typeof ACTION_KEYS)[keyof typeof ACTION_KEYS]>> =
    ACTION_KEYS
  const areaKeys: Partial<Record<string, (typeof AREA_KEYS)[keyof typeof AREA_KEYS]>> = AREA_KEYS

  const target = (value: StaffActivityTargetDto | null): string => {
    if (!value) return noValue
    if (value.display === 'self') return t('target.self')
    if (value.display === 'hidden') return t('target.hidden')
    if (value.display === 'named' && value.name) return value.name
    if (value.type === 'role') return value.name ?? t('target.deletedRole')
    return t('target.deletedAccount')
  }

  return {
    action: (item: Pick<StaffActivityDto, 'action'>) => {
      const key = actionKeys[item.action]
      return key ? t(key) : t('unknownAction')
    },
    area: (item: Pick<StaffActivityDto, 'area'>) => {
      const key = areaKeys[item.area]
      return key ? t(key) : t('unknownArea')
    },
    target,
  }
}
