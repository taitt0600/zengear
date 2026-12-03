'use client'

import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslations } from 'next-intl'
import { useState, type BaseSyntheticEvent } from 'react'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { NO_FORM_PROBLEMS } from '@/components/app/form-problems'
import { useProblemToast } from '@/hooks/use-problem-toast'
import type { StaffDto } from '@/lib/api/generated/model'
import { staffUpdateSchema, type StaffUpdateInput, type StaffUpdateValues } from '../schemas'
import { editOutcome, UPDATE_FIELDS } from '../utils/staff-edit'
import { useUpdateStaff } from './use-staff-update'

/** What the sheet "Cập nhật thông tin" needs of the account. */
export type UpdateAccount = Pick<StaffDto, 'id' | 'name' | 'joinedDate' | 'workPhone'>

/**
 * The form of the sheet "Cập nhật thông tin" (SCR-STF-03, STF-11): filled with the account's values, checked as on
 * SCR-STF-02, sent with the `If-Match` of the loaded account. A 400, or a 409 on a field (a joined date after the left
 * date, R-USR-07), stays under its field; the other answers follow `editOutcome`, and `onDone` closes the sheet.
 */
export function useUpdateForm(
  account: UpdateAccount,
  etag: string | undefined,
  onDone: () => void,
) {
  const t = useTranslations('staff')
  const showProblem = useProblemToast()
  const update = useUpdateStaff(account.id)
  const [problems, setProblems] = useState(NO_FORM_PROBLEMS)
  const form = useForm<StaffUpdateInput, unknown, StaffUpdateValues>({
    resolver: zodResolver(
      staffUpdateSchema({
        nameRequired: t('create.validation.nameRequired'),
        nameTooLong: t('create.validation.nameTooLong'),
        workPhoneInvalid: t('create.validation.workPhoneInvalid'),
        joinedDateRequired: t('account.updateSheet.joinedDateRequired'),
      }),
    ),
    defaultValues: {
      name: account.name,
      workPhone: account.workPhone ?? '',
      joinedDate: account.joinedDate,
    },
  })

  function showFailure(error: unknown) {
    const outcome = editOutcome(error, UPDATE_FIELDS)
    if (outcome.kind === 'session') return
    if (outcome.kind === 'form') {
      let first = true
      for (const field of UPDATE_FIELDS) {
        const message = outcome.byField[field]
        if (!message) continue
        form.setError(field, { message }, { shouldFocus: first })
        first = false
      }
      setProblems({ texts: outcome.other, focus: first })
      return
    }
    showProblem(error)
    if (outcome.kind === 'closes') onDone()
  }

  const send = form.handleSubmit(async ({ name, workPhone, joinedDate }) => {
    setProblems(NO_FORM_PROBLEMS)
    try {
      await update.mutateAsync({
        id: account.id,
        // The schema refuses a null joined date before this runs.
        data: { name, workPhone, joinedDate: joinedDate ?? '' },
        headers: etag ? { 'If-Match': etag } : undefined,
      })
    } catch (error) {
      showFailure(error)
      return
    }
    toast.success(t('account.updated'))
    onDone()
  })
  // The form's submit event expects nothing back: the promise is handled inside send.
  const submit = (event: BaseSyntheticEvent) => void send(event)

  return { form, submit, problems, pending: form.formState.isSubmitting }
}
