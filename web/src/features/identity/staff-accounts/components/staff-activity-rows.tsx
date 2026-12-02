'use client'

import { useTranslations } from 'next-intl'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import type { StaffActivityDto } from '@/lib/api/generated/model'
import { useStaffActivityTexts } from '../hooks/use-staff-activity-texts'
import { useDateTime } from '../hooks/use-staff-texts'

/**
 * Presentational: the events of the activity card (SCR-STF-03, STF-13), newest first — from `@xl` of the card a Table
 * (time `dd/MM/yyyy HH:mm`, action, target, area), below it a list (action · target over time · area); CSS shows one.
 * Each row takes `tabindex="-1"` and `data-activity-row` (its place), so that the focus can move to the first row a
 * load added; a long target wraps.
 */
export function StaffActivityRows({ items }: { items: StaffActivityDto[] }) {
  const t = useTranslations('staff.account.activity')
  const texts = useStaffActivityTexts()
  const showTime = useDateTime()
  const row = (index: number) => ({
    tabIndex: -1,
    'data-activity-row': index,
    className: 'focus:outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50',
  })

  return (
    <>
      <div className="hidden @xl:block">
        <Table aria-label={t('tableLabel')}>
          <TableHeader>
            <TableRow>
              <TableHead className="w-40">{t('columns.time')}</TableHead>
              <TableHead>{t('columns.action')}</TableHead>
              <TableHead>{t('columns.target')}</TableHead>
              <TableHead className="w-32">{t('columns.area')}</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((item, index) => (
              <TableRow key={item.id} {...row(index)}>
                <TableCell className="tabular-nums">{showTime(item.occurredAt)}</TableCell>
                <TableCell>{texts.action(item)}</TableCell>
                <TableCell className="break-words whitespace-normal">
                  {texts.target(item.target)}
                </TableCell>
                <TableCell>{texts.area(item)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <ul aria-label={t('tableLabel')} className="divide-y @xl:hidden">
        {items.map((item, index) => (
          <li
            key={item.id}
            {...row(index)}
            className={`flex flex-col gap-1 py-3 ${row(index).className}`}
          >
            <span className="break-words">
              {t('listLine', { action: texts.action(item), target: texts.target(item.target) })}
            </span>
            <span className="text-sm text-muted-foreground">
              {t('listMeta', { time: showTime(item.occurredAt), area: texts.area(item) })}
            </span>
          </li>
        ))}
      </ul>
    </>
  )
}
