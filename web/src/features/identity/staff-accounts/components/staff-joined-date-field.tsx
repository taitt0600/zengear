'use client'

import { CalendarIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useId, useState, type Ref } from 'react'
import { RequiredMark } from '@/components/app/required-note'
import { Button } from '@/components/ui/button'
import { Calendar } from '@/components/ui/calendar'
import { Field, FieldDescription, FieldError, FieldLabel } from '@/components/ui/field'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { useDay } from '../hooks/use-staff-texts'
import { calendarDate, calendarDay } from '../utils/staff-account'

// The years the picker offers: 50 back and 1 ahead of today (SCR-STF-02, SCR-STF-03); the API checks the range.
const YEARS_BACK = 50
const YEARS_AHEAD = 1

/**
 * The field "Ngày vào làm" (SCR-STF-02, and the sheet "Cập nhật thông tin" of SCR-STF-03): a date picker of one month,
 * Monday first, today in Vietnam marked, with the month and the year in dropdowns; `required`, so that a second click
 * never empties it. An account may have no joined date yet: the button then shows the muted "—" beside its icon, as
 * the Layout asks, so that it is never a button with only an icon. `hint` is the line under it, `error` the text of the
 * schema or of the API on `#/joinedDate`; `ref` is the button, for the `field.ref` of React Hook Form's `Controller`,
 * which focuses the first invalid field of the form.
 */
export function StaffJoinedDateField({
  value,
  onChange,
  today,
  hint,
  error,
  ref,
}: {
  value: string | null
  onChange: (value: string) => void
  today: string
  hint: string
  error?: string
  ref?: Ref<HTMLButtonElement>
}) {
  const t = useTranslations('staff.list')
  const show = useDay()
  const [open, setOpen] = useState(false)
  const id = useId()
  const selected = value ? calendarDate(value) : undefined
  const now = calendarDate(today)
  const described = [`${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ')

  return (
    <Field data-invalid={error ? true : undefined}>
      <FieldLabel id={`${id}-label`} htmlFor={id}>
        {t('columns.joinedDate')}
        <RequiredMark />
      </FieldLabel>
      <Popover open={open} onOpenChange={setOpen}>
        <PopoverTrigger asChild>
          {/* Named by its label and the day it shows. */}
          <Button
            ref={ref}
            id={id}
            type="button"
            variant="outline"
            className="w-full justify-between font-normal sm:w-60"
            aria-labelledby={`${id}-label ${id}`}
            aria-describedby={described}
            aria-invalid={error ? true : undefined}
          >
            {value ? show(value) : <span className="text-muted-foreground">{t('noValue')}</span>}
            <CalendarIcon data-icon="inline-end" aria-hidden />
          </Button>
        </PopoverTrigger>
        <PopoverContent
          className="w-auto p-0"
          align="start"
          onOpenAutoFocus={(event) => {
            // The day react-day-picker leaves in the tab order, as in StaffLeftDateField.
            event.preventDefault()
            const content = event.currentTarget as HTMLElement
            content.querySelector<HTMLElement>('[role=grid] button[tabindex="0"]')?.focus()
          }}
        >
          <Calendar
            mode="single"
            required
            captionLayout="dropdown"
            selected={selected}
            defaultMonth={selected ?? now}
            weekStartsOn={1}
            today={now}
            startMonth={new Date(now.getFullYear() - YEARS_BACK, 0)}
            endMonth={new Date(now.getFullYear() + YEARS_AHEAD, 11)}
            onSelect={(date) => {
              onChange(calendarDay(date))
              setOpen(false)
            }}
          />
        </PopoverContent>
      </Popover>
      <FieldDescription id={`${id}-hint`}>{hint}</FieldDescription>
      {error && <FieldError id={`${id}-error`}>{error}</FieldError>}
    </Field>
  )
}
