import { describe, expect, it } from 'vitest'
import { reachedMilestone } from './tracker'

describe('reachedMilestone', () => {
  it('reads an admission as done when the status says done', () => {
    expect(reachedMilestone('Admission', 'Done')).toBe(true)
    expect(reachedMilestone('Admission', 'Trent (Done - 17/11/2026), VIU (Awaiting Documents)')).toBe(true)
    expect(reachedMilestone('Admission', 'Not done')).toBe(false)
    expect(reachedMilestone('Admission', 'Abandoned')).toBe(false)
    expect(reachedMilestone('Admission', 'Awaiting Documents')).toBe(false)
  })

  it('reads a visa as submitted when the status says submitted', () => {
    expect(reachedMilestone('Visa', 'Submitted to Border Pass')).toBe(true)
    expect(reachedMilestone('Visa', 'Not submitted')).toBe(false)
    expect(reachedMilestone('Visa', 'Unsubmitted')).toBe(false)
    expect(reachedMilestone('Visa', 'Biometrics done')).toBe(false)
  })
})
