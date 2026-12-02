'use client'

import { CalendarIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Calendar } from '@/components/ui/calendar'
import { Field, FieldLabel } from '@/components/ui/field'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { useDay } from '../hooks/use-staff-texts'
import { calendarDate, calendarDay } from '../utils/staff-account'
import { addDays, MAX_RANGE_DAYS } from '../utils/staff-activity'

/**
 * The range picker "Khoảng thời gian" of the activity card (SCR-STF-03, STF-13): a Popover with a Calendar of two
 * months, Monday first, today in Vietnam marked and no day after it. A range is always set: the first click starts a new
 * one, the second ends it (the same day for one day) and applies it; while it is open, the days more than 92 days from
 * its start are disabled (DEC-134 (2), the API still checks).
 */
export function StaffActivityRange({
  from,
  to,
  today,
  onChange,
}: {
  from: string
  to: string
  today: string
  onChange: (range: { from: string; to: string }) => void
}) {
  const t = useTranslations('staff.account.activity')
  const show = useDay()
  const id = useId()
  const [open, setOpen] = useState(false)
  const [start, setStart] = useState<string>()
  const latest = calendarDate(today)
  const reach = MAX_RANGE_DAYS - 1
  const disabled = [
    { after: latest },
    ...(start
      ? [
          { after: calendarDate(addDays(start, reach)) },
          { before: calendarDate(addDays(start, -reach)) },
        ]
      : []),
  ]

  const pick = (day: string) => {
    if (!start) {
      setStart(day)
      return
    }
    setStart(undefined)
    setOpen(false)
    onChange(day < start ? { from: day, to: start } : { from: start, to: day })
  }

  return (
    <Field className="w-auto">
      <FieldLabel id={`${id}-label`} htmlFor={id}>
        {t('range')}
      </FieldLabel>
      <Popover
        open={open}
        onOpenChange={(next) => {
          setOpen(next)
          setStart(undefined)
        }}
      >
        <PopoverTrigger asChild>
          {/* Named by its label and the range it shows. */}
          <Button
            id={id}
            type="button"
            variant="outline"
            className="w-full justify-between font-normal @xl:w-64"
            aria-labelledby={`${id}-label ${id}`}
          >
            {t('rangeValue', { from: show(from), to: show(to) })}
            <CalendarIcon data-icon="inline-end" aria-hidden />
          </Button>
        </PopoverTrigger>
        <PopoverContent className="w-auto p-0" align="start">
          <Calendar
            mode="range"
            numberOfMonths={2}
            selected={
              start
                ? { from: calendarDate(start), to: undefined }
                : { from: calendarDate(from), to: calendarDate(to) }
            }
            defaultMonth={calendarDate(addDays(to, -31))}
            weekStartsOn={1}
            today={latest}
            endMonth={latest}
            disabled={disabled}
            onSelect={(_, day) => pick(calendarDay(day))}
          />
        </PopoverContent>
      </Popover>
    </Field>
  )
}
