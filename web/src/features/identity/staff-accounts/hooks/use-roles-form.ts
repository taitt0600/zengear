'use client'

import { zodResolver } from '@hookform/resolvers/zod'
import { useQuery } from '@tanstack/react-query'
import { useTranslations } from 'next-intl'
import { useEffect, useRef, useState, type BaseSyntheticEvent } from 'react'
import { useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { NO_FORM_PROBLEMS } from '@/components/app/form-problems'
import { useProblemToast } from '@/hooks/use-problem-toast'
import type { StaffDto } from '@/lib/api/generated/model'
import { assignableRolesQuery } from '../api/assignable-roles'
import type { RolesOptions } from '../components/staff-create-roles-field'
import { staffRolesSchema, type StaffRolesValues } from '../schemas'
import { editOutcome, ROLES_FIELDS } from '../utils/staff-edit'
import { useReplaceStaffRoles } from './use-staff-update'

/** What the dialog "Sửa vai trò" needs of the account. */
export type RolesAccount = Pick<StaffDto, 'id' | 'name' | 'roles'>

/**
 * The form of the dialog "Sửa vai trò" (SCR-STF-03, STF-11): the roles the user may give (DEC-160), the account's
 * ticked; sent whole with the `If-Match` of the loaded account. None ticked, or a 400 or 409 on the roles (R-SEC-01,
 * R-SEC-02, R-SEC-12, R-TX-11), shows under the group and focuses its first box; the other answers follow
 * `editOutcome`, and `onDone` closes the dialog.
 */
export function useRolesForm(account: RolesAccount, etag: string | undefined, onDone: () => void) {
  const t = useTranslations('staff')
  const showProblem = useProblemToast()
  const replace = useReplaceStaffRoles(account.id)
  const roles = useQuery(assignableRolesQuery())
  const [problems, setProblems] = useState(NO_FORM_PROBLEMS)
  const firstBox = useRef<HTMLButtonElement>(null)
  const form = useForm<StaffRolesValues>({
    resolver: zodResolver(
      staffRolesSchema({
        rolesRequired: t('create.validation.rolesRequired'),
        rolesTooMany: t('create.validation.rolesTooMany'),
      }),
    ),
    defaultValues: { roleIds: account.roles.map((role) => role.id) },
  })
  const error = form.formState.errors.roleIds?.message
  // The boxes are buttons that React Hook Form does not register: a refusal of the group focuses the first one.
  const submitCount = form.formState.submitCount
  useEffect(() => {
    if (error) firstBox.current?.focus()
  }, [error, submitCount])

  function showFailure(failure: unknown) {
    const outcome = editOutcome(failure, ROLES_FIELDS)
    if (outcome.kind === 'session') return
    if (outcome.kind === 'form') {
      if (outcome.byField.roleIds) form.setError('roleIds', { message: outcome.byField.roleIds })
      setProblems({ texts: outcome.other, focus: !outcome.byField.roleIds })
      return
    }
    showProblem(failure)
    if (outcome.kind === 'closes') onDone()
  }

  const send = form.handleSubmit(async ({ roleIds }) => {
    setProblems(NO_FORM_PROBLEMS)
    try {
      await replace.mutateAsync({
        id: account.id,
        data: { roleIds },
        headers: etag ? { 'If-Match': etag } : undefined,
      })
    } catch (failure) {
      showFailure(failure)
      return
    }
    toast.success(t('account.rolesUpdated'))
    onDone()
  })
  // The form's submit event expects nothing back: the promise is handled inside send.
  const submit = (event: BaseSyntheticEvent) => void send(event)

  const options: RolesOptions = {
    roles: roles.data,
    error: roles.error,
    retrying: roles.isFetching,
    retry: () => void roles.refetch(),
  }
  return {
    form,
    submit,
    problems,
    options,
    error,
    firstBox,
    // "Lưu" waits for the roles: without them nothing can be ticked or kept.
    ready: roles.data !== undefined && roles.data.length > 0,
    pending: form.formState.isSubmitting,
  }
}
