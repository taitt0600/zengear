'use client'

import { useTranslations } from 'next-intl'
import { useId } from 'react'
import { Field, FieldLabel } from '@/components/ui/field'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { ToggleGroup, ToggleGroupItem } from '@/components/ui/toggle-group'
import { ActivityAction, ActivityArea, ActivityScope } from '@/lib/api/generated/model'
import type { StaffActivity } from '../hooks/use-staff-activity'
import { useStaffActivityTexts } from '../hooks/use-staff-activity-texts'
import { StaffActivityRange } from './staff-activity-range'

const ALL = 'all'

const SCOPE_KEYS = { all: 'scopeAll', by: 'scopeBy', on: 'scopeOn' } as const satisfies Record<
  ActivityScope,
  string
>

/**
 * The fields of the activity filters (SCR-STF-03, STF-13), in the row of the card from `@xl` and in the Sheet below it:
 * the range, the Selects "Loại hoạt động" (the actions of the catalog) and "Khu vực" (its four areas), "Tất cả" by
 * default, and the ToggleGroup "Liên quan". Each change applies at once.
 */
export function StaffActivityFields({ activity }: { activity: StaffActivity }) {
  const t = useTranslations('staff.account.activity')
  const texts = useStaffActivityTexts()
  const id = useId()
  const { filters, setFilters } = activity

  return (
    <>
      <StaffActivityRange
        from={filters.from}
        to={filters.to}
        today={activity.today}
        onChange={(range) => setFilters(range)}
      />
      <Field className="w-auto">
        <FieldLabel htmlFor={`${id}-type`}>{t('type')}</FieldLabel>
        <Select
          value={filters.action ?? ALL}
          onValueChange={(value) =>
            setFilters({ action: value === ALL ? undefined : (value as ActivityAction) })
          }
        >
          <SelectTrigger id={`${id}-type`} className="w-full @xl:w-56">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>{t('all')}</SelectItem>
            {Object.values(ActivityAction).map((action) => (
              <SelectItem key={action} value={action}>
                {texts.action({ action })}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </Field>
      <Field className="w-auto">
        <FieldLabel htmlFor={`${id}-area`}>{t('area')}</FieldLabel>
        <Select
          value={filters.area ?? ALL}
          onValueChange={(value) =>
            setFilters({ area: value === ALL ? undefined : (value as ActivityArea) })
          }
        >
          <SelectTrigger id={`${id}-area`} className="w-full @xl:w-40">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>{t('all')}</SelectItem>
            {Object.values(ActivityArea).map((area) => (
              <SelectItem key={area} value={area}>
                {texts.area({ area })}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </Field>
      <Field className="w-auto">
        <FieldLabel id={`${id}-scope`}>{t('scope')}</FieldLabel>
        <ToggleGroup
          type="single"
          variant="outline"
          aria-labelledby={`${id}-scope`}
          value={filters.scope}
          // A click on the pressed item would empty it: the scope always has a value.
          onValueChange={(value) => value && setFilters({ scope: value as ActivityScope })}
        >
          {Object.values(ActivityScope).map((scope) => (
            <ToggleGroupItem key={scope} value={scope}>
              {t(SCOPE_KEYS[scope])}
            </ToggleGroupItem>
          ))}
        </ToggleGroup>
      </Field>
    </>
  )
}
