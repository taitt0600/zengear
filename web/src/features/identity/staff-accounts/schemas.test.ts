import { describe, expect, it } from 'vitest'
import { staffDisableSchema, staffRolesSchema, staffUpdateSchema } from './schemas'

// The shape of the dialog "Khóa tài khoản" (SCR-STF-03) before it sends; the API decides the dates (R-USR-07).
describe('staffDisableSchema', () => {
  it('takes an account locked without a left date', () => {
    expect(staffDisableSchema.safeParse({ leaving: false, leftDate: null }).success).toBe(true)
  })

  it('takes a person who left with their last working day', () => {
    expect(staffDisableSchema.safeParse({ leaving: true, leftDate: '2026-11-05' }).success).toBe(
      true,
    )
  })

  it('refuses a person who left without a day, which the dialog cannot reach', () => {
    const result = staffDisableSchema.safeParse({ leaving: true, leftDate: null })
    expect(result.success).toBe(false)
    expect(result.error?.issues[0].path).toEqual(['leftDate'])
  })
})

const UPDATE_TEXTS = {
  nameRequired: 'name required',
  nameTooLong: 'name too long',
  workPhoneInvalid: 'phone invalid',
  joinedDateRequired: 'date required',
}

// The sheet "Cập nhật thông tin" (STF-11, R-USR-20): the checks of SCR-STF-02 before it sends; the API decides.
describe('staffUpdateSchema', () => {
  const schema = staffUpdateSchema(UPDATE_TEXTS)
  const valid = { name: '  Trần Thị Bình ', workPhone: ' 0901234567 ', joinedDate: '2026-11-01' }

  it('trims the name and the phone', () => {
    expect(schema.parse(valid)).toEqual({
      name: 'Trần Thị Bình',
      workPhone: '0901234567',
      joinedDate: '2026-11-01',
    })
  })

  it('sends an empty phone as null, which clears it', () => {
    expect(schema.parse({ ...valid, workPhone: '  ' }).workPhone).toBeNull()
  })

  it.each([
    [{ name: '   ' }, ['name'], 'name required'],
    [{ name: 'a'.repeat(101) }, ['name'], 'name too long'],
    [{ workPhone: '12345' }, ['workPhone'], 'phone invalid'],
    [{ workPhone: '09-0123-4567' }, ['workPhone'], 'phone invalid'],
    [{ joinedDate: null }, ['joinedDate'], 'date required'],
  ])('refuses %o under its field', (change, path, message) => {
    const result = schema.safeParse({ ...valid, ...change })
    expect(result.success).toBe(false)
    expect(result.error?.issues[0]).toMatchObject({ path, message })
  })

  it('takes a name of 100 units and a phone with a leading +', () => {
    expect(
      schema.safeParse({ ...valid, name: 'a'.repeat(100), workPhone: '+84901234567' }).success,
    ).toBe(true)
  })
})

// The dialog "Sửa vai trò" (STF-11, R-SEC-01): at least one role, at most 20.
describe('staffRolesSchema', () => {
  const schema = staffRolesSchema({ rolesRequired: 'none', rolesTooMany: 'too many' })

  it('takes one role', () => {
    expect(schema.safeParse({ roleIds: ['a'] }).success).toBe(true)
  })

  it('refuses no role', () => {
    expect(schema.safeParse({ roleIds: [] }).error?.issues[0].message).toBe('none')
  })

  it('refuses more than 20 roles', () => {
    const roleIds = Array.from({ length: 21 }, (_, index) => `r${index}`)
    expect(schema.safeParse({ roleIds }).error?.issues[0].message).toBe('too many')
  })
})
