// The log of paper copies destroyed (BR-12.7). Nichotan keeps paper copies only until a student's application process is complete,
// then burns them. Only the paper is destroyed: this log records that it happened, and the student's online record stays as it is.

export type PaperDestructionReason = 'Withdrawn' | 'Arrived' | 'CaseClosed'
export type PaperDestructionMethod = 'Burned'

export interface PaperCopyDestruction {
  id: string
  candidateId: string
  candidateName: string
  destroyedOn: string
  reason: PaperDestructionReason
  method: PaperDestructionMethod
  description: string
  destroyedBy: string | null
  recordedAtUtc: string
}

export const destructionReasonLabel: Record<PaperDestructionReason, string> = {
  Withdrawn: 'Student withdrew',
  Arrived: 'Student arrived at their institution',
  CaseClosed: 'Case closed (e.g. rejected or visa refused)',
}

export const destructionReasons: PaperDestructionReason[] = ['Withdrawn', 'Arrived', 'CaseClosed']

export const destructionMethodLabel: Record<PaperDestructionMethod, string> = { Burned: 'Burned' }
