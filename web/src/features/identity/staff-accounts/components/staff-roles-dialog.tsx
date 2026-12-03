'use client'

import { LoaderCircleIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'
import { FormProblems } from '@/components/app/form-problems'
import { RequiredNote } from '@/components/app/required-note'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '@/components/ui/dialog'
import { useRolesForm, type RolesAccount } from '../hooks/use-roles-form'
import { StaffCreateRolesField } from './staff-create-roles-field'

/**
 * The dialog "Sửa vai trò" of SCR-STF-03 (STF-11; R-USR-20, R-SEC-01, R-SEC-02, R-SEC-07, R-SEC-12): the roles field of
 * SCR-STF-02, fed by the roles the user may give, the account's roles ticked. Its form mounts at each opening, so it
 * starts from the account's roles every time; the focus goes back to `trigger` when it closes.
 */
export function StaffRolesDialog({
  account,
  etag,
  trigger,
  open,
  onOpenChange,
}: {
  account: RolesAccount
  etag: string | undefined
  trigger: ReactNode
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogTrigger asChild>{trigger}</DialogTrigger>
      <DialogContent className="max-h-[90dvh] overflow-y-auto sm:max-w-lg">
        <RolesForm account={account} etag={etag} onDone={() => onOpenChange(false)} />
      </DialogContent>
    </Dialog>
  )
}

function RolesForm({
  account,
  etag,
  onDone,
}: {
  account: RolesAccount
  etag: string | undefined
  onDone: () => void
}) {
  const t = useTranslations('staff.account')
  const { form, submit, problems, options, error, firstBox, ready, pending } = useRolesForm(
    account,
    etag,
    onDone,
  )

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-4">
      <DialogHeader>
        <DialogTitle>{t('rolesDialog.title')}</DialogTitle>
        <DialogDescription>
          {t('rolesDialog.description', { name: account.name })}
        </DialogDescription>
        <RequiredNote />
      </DialogHeader>
      <FormProblems problems={problems} />
      <StaffCreateRolesField
        options={options}
        value={form.watch('roleIds')}
        onChange={(roleIds) =>
          form.setValue('roleIds', roleIds, { shouldValidate: form.formState.isSubmitted })
        }
        error={error}
        emptyDescription={t('rolesDialog.noRolesDescription')}
        errorDescription={t('rolesDialog.rolesErrorDescription')}
        firstBox={firstBox}
      />
      <DialogFooter>
        <DialogClose asChild>
          <Button type="button" variant="outline">
            {t('cancel')}
          </Button>
        </DialogClose>
        <Button type="submit" disabled={!ready || pending}>
          {pending && (
            <LoaderCircleIcon className="animate-spin" data-icon="inline-start" aria-hidden />
          )}
          {t('rolesDialog.submit')}
        </Button>
      </DialogFooter>
    </form>
  )
}
