import { sessionOutcome } from '@/features/identity/access'
import { ApiError, fieldErrors, type FieldErrors } from '@/lib/api/problems'

/**
 * What the sheet "Cập nhật thông tin" or the dialog "Sửa vai trò" of SCR-STF-03 (STF-11) does with a refused "Lưu",
 * as its answers table says:
 * - `session`: an answer about the session, left to the admin layout's rules;
 * - `form`: a 400, or a 409 with an item on a field of the form, stays in it (under the field, the rest at its top);
 * - `closes`: a 403, 404, another 409, 412 or 428 goes to a toast, the form closes and the account reloads (it changed,
 *   or the user may no longer edit it);
 * - `stays`: a 500 or no answer goes to a toast and the form stays open with what was entered, so "Lưu" sends it again.
 */
export type EditOutcome<F extends string> =
  { kind: 'session' } | ({ kind: 'form' } & FieldErrors<F>) | { kind: 'closes' } | { kind: 'stays' }

const CLOSES = new Set([403, 404, 409, 412, 428])

export function editOutcome<F extends string>(
  error: unknown,
  fields: readonly F[],
): EditOutcome<F> {
  if (sessionOutcome(error)) return { kind: 'session' }
  if (!(error instanceof ApiError)) return { kind: 'stays' }
  const errors = fieldErrors(error.problem, fields)
  const onField = Object.keys(errors.byField).length > 0
  if (error.status === 400 || (error.status === 409 && onField)) return { kind: 'form', ...errors }
  return CLOSES.has(error.status) ? { kind: 'closes' } : { kind: 'stays' }
}

/** The fields of the sheet "Cập nhật thông tin", as the pointers of PATCH name them. */
export const UPDATE_FIELDS = ['name', 'workPhone', 'joinedDate'] as const

/** The field of the dialog "Sửa vai trò", as the pointers of PUT name it. */
export const ROLES_FIELDS = ['roleIds'] as const
