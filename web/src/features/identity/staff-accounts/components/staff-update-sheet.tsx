'use client'

import { LoaderCircleIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useId, type ReactNode } from 'react'
import { Controller } from 'react-hook-form'
import { FormProblems } from '@/components/app/form-problems'
import { RequiredMark, RequiredNote } from '@/components/app/required-note'
import { Button } from '@/components/ui/button'
import { Field, FieldDescription, FieldError, FieldGroup, FieldLabel } from '@/components/ui/field'
import { Input } from '@/components/ui/input'
import {
  Sheet,
  SheetClose,
  SheetContent,
  SheetDescription,
  SheetFooter,
  SheetHeader,
  SheetTitle,
  SheetTrigger,
} from '@/components/ui/sheet'
import { useIsMobile } from '@/hooks/use-mobile'
import { useUpdateForm, type UpdateAccount } from '../hooks/use-update-form'
import { todayInVietnam } from '../utils/staff-account'
import { StaffJoinedDateField } from './staff-joined-date-field'

/**
 * The sheet "Cập nhật thông tin" of SCR-STF-03 (STF-11; R-USR-20, R-USR-24, DEC-132): the name, the work phone and the
 * joined date, filled with the account's values; no employee code (it never changes), no email or roles (the card
 * "Tài khoản"). On the right, at the bottom of a narrow screen. Its form mounts at each opening, so it starts from the
 * account's values every time; the focus goes back to `trigger` when it closes.
 */
export function StaffUpdateSheet({
  account,
  etag,
  trigger,
  open,
  onOpenChange,
}: {
  account: UpdateAccount
  etag: string | undefined
  trigger: ReactNode
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const narrow = useIsMobile()
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetTrigger asChild>{trigger}</SheetTrigger>
      <SheetContent side={narrow ? 'bottom' : 'right'} className="overflow-y-auto sm:max-w-md">
        <UpdateForm account={account} etag={etag} onDone={() => onOpenChange(false)} />
      </SheetContent>
    </Sheet>
  )
}

function UpdateForm({
  account,
  etag,
  onDone,
}: {
  account: UpdateAccount
  etag: string | undefined
  onDone: () => void
}) {
  const t = useTranslations('staff')
  const { form, submit, problems, pending } = useUpdateForm(account, etag, onDone)
  const { errors } = form.formState
  const id = useId()

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-4">
      <SheetHeader>
        <SheetTitle>{t('account.updateSheet.title')}</SheetTitle>
        <SheetDescription>{t('account.updateSheet.description')}</SheetDescription>
        <RequiredNote />
      </SheetHeader>
      <div className="flex flex-col gap-4 px-4">
        <FormProblems problems={problems} />
        <FieldGroup>
          <Field data-invalid={errors.name ? true : undefined}>
            <FieldLabel htmlFor={`${id}-name`}>
              {t('list.columns.name')}
              <RequiredMark />
            </FieldLabel>
            <Input
              id={`${id}-name`}
              required
              autoComplete="off"
              aria-invalid={errors.name ? true : undefined}
              aria-describedby={`${id}-name-hint`}
              {...form.register('name')}
            />
            {errors.name && <FieldError>{errors.name.message}</FieldError>}
            <FieldDescription id={`${id}-name-hint`}>
              {t('account.updateSheet.nameHint')}
            </FieldDescription>
          </Field>
          <Field data-invalid={errors.workPhone ? true : undefined}>
            <FieldLabel htmlFor={`${id}-phone`}>{t('account.workPhone')}</FieldLabel>
            <Input
              id={`${id}-phone`}
              type="tel"
              autoComplete="off"
              placeholder={t('account.updateSheet.workPhonePlaceholder')}
              aria-invalid={errors.workPhone ? true : undefined}
              aria-describedby={`${id}-phone-hint`}
              {...form.register('workPhone')}
            />
            {errors.workPhone && <FieldError>{errors.workPhone.message}</FieldError>}
            <FieldDescription id={`${id}-phone-hint`}>
              {t('account.updateSheet.workPhoneHint')}
            </FieldDescription>
          </Field>
          {/* A Controller, so that its ref takes the focus in the order of the fields. */}
          <Controller
            control={form.control}
            name="joinedDate"
            render={({ field }) => (
              <StaffJoinedDateField
                ref={field.ref}
                value={field.value}
                onChange={field.onChange}
                today={todayInVietnam()}
                hint={t('account.updateSheet.joinedDateHint')}
                error={errors.joinedDate?.message}
              />
            )}
          />
        </FieldGroup>
      </div>
      <SheetFooter>
        <Button type="submit" disabled={pending}>
          {pending && (
            <LoaderCircleIcon className="animate-spin" data-icon="inline-start" aria-hidden />
          )}
          {t('account.updateSheet.submit')}
        </Button>
        <SheetClose asChild>
          <Button type="button" variant="outline">
            {t('account.cancel')}
          </Button>
        </SheetClose>
      </SheetFooter>
    </form>
  )
}
