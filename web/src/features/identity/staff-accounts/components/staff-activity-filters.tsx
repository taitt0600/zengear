'use client'

import { FilterIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { Button } from '@/components/ui/button'
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
  SheetTrigger,
} from '@/components/ui/sheet'
import type { StaffActivity } from '../hooks/use-staff-activity'
import { StaffActivityFields } from './staff-activity-fields'

/**
 * The filters of the activity card (SCR-STF-03, STF-13): from `@xl` of the card a row that wraps, with "Xóa bộ lọc";
 * below `@xl` one Button "Bộ lọc ({count})" that opens a Sheet from the bottom with the same fields. Both stay mounted
 * and CSS shows one, as the navigation of the page does.
 */
export function StaffActivityFilters({ activity }: { activity: StaffActivity }) {
  const t = useTranslations('staff.account.activity')
  return (
    <>
      <div className="hidden flex-wrap items-end gap-4 @xl:flex">
        <StaffActivityFields activity={activity} />
        <Button variant="ghost" onClick={activity.clear}>
          {t('clear')}
        </Button>
      </div>
      <div className="@xl:hidden">
        <Sheet>
          <SheetTrigger asChild>
            <Button variant="outline">
              <FilterIcon aria-hidden />
              {t('filters', { count: activity.filterCount })}
            </Button>
          </SheetTrigger>
          <SheetContent side="bottom">
            <SheetHeader>
              <SheetTitle>{t('filtersSheet.title')}</SheetTitle>
              <SheetDescription>{t('filtersSheet.description')}</SheetDescription>
            </SheetHeader>
            <div className="flex flex-col gap-4 px-4 pb-4">
              <StaffActivityFields activity={activity} />
              <Button variant="ghost" className="self-start" onClick={activity.clear}>
                {t('clear')}
              </Button>
            </div>
          </SheetContent>
        </Sheet>
      </div>
    </>
  )
}
