import { z } from 'zod'

/**
 * The dialog "Khóa tài khoản" of SCR-STF-03: whether the person left, and their last working day (`yyyy-MM-dd`). The
 * shape only: the API decides whether the day is allowed (R-USR-07). "Left without a day" has no text of its own,
 * since the dialog cannot reach it (ticking picks today, and the calendar never empties its day): a guard on the type.
 */
export const staffDisableSchema = z
  .object({ leaving: z.boolean(), leftDate: z.string().nullable() })
  .refine((value) => !value.leaving || value.leftDate !== null, { path: ['leftDate'] })

export type StaffDisableValues = z.infer<typeof staffDisableSchema>

// The limits of StaffCreateRequestValidator, which PATCH and PUT share (DEC-132 (1)); the API still checks them.
const NAME_MAX_LENGTH = 100
const WORK_PHONE = /^\+?[0-9]{8,15}$/
const MAX_ROLES = 20

/**
 * The sheet "Cập nhật thông tin" of SCR-STF-03 (STF-11): the name trimmed, the work phone trimmed and empty as null
 * (which clears it), the joined date `yyyy-MM-dd`, required although an account may have none yet. The texts are those
 * of SCR-STF-02, the same checks.
 */
export function staffUpdateSchema(messages: {
  nameRequired: string
  nameTooLong: string
  workPhoneInvalid: string
  joinedDateRequired: string
}) {
  return z.object({
    name: z
      .string()
      .trim()
      .min(1, { error: messages.nameRequired })
      // Not .max(): Zod counts code points there, while the API counts UTF-16 units.
      .refine((name) => name.length <= NAME_MAX_LENGTH, { error: messages.nameTooLong }),
    workPhone: z
      .string()
      .trim()
      .refine((phone) => phone === '' || WORK_PHONE.test(phone), {
        error: messages.workPhoneInvalid,
      })
      .transform((phone) => (phone === '' ? null : phone)),
    joinedDate: z
      .string()
      .nullable()
      .refine((date) => date !== null, { error: messages.joinedDateRequired }),
  })
}

export type StaffUpdateInput = z.input<ReturnType<typeof staffUpdateSchema>>
export type StaffUpdateValues = z.output<ReturnType<typeof staffUpdateSchema>>

/** The dialog "Sửa vai trò" of SCR-STF-03 (STF-11): the ids of the ticked roles, 1 to 20 (R-SEC-01). */
export function staffRolesSchema(messages: { rolesRequired: string; rolesTooMany: string }) {
  return z.object({
    roleIds: z
      .array(z.string())
      .min(1, { error: messages.rolesRequired })
      .max(MAX_ROLES, { error: messages.rolesTooMany }),
  })
}

export type StaffRolesValues = z.infer<ReturnType<typeof staffRolesSchema>>
