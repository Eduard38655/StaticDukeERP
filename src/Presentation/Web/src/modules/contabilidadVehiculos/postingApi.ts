import { z } from 'zod'
import { solicitar } from '@/lib/http'

const num = z.coerce.number().pipe(z.number().finite())
const text = z.string().nullable().transform((value) => value ?? '')

/** 0 = confirmada (reproducida por los asientos «PASE» históricos), 1 = inferida (cuenta tomada de la configuración actual). */
export const ruleLabelSchema = z.union([z.literal(0), z.literal(1)])
export type RuleLabel = z.infer<typeof ruleLabelSchema>

const lineRuleSchema = z.object({
  order: num, side: z.union([z.literal(0), z.literal(1)]), configNumber: num, amountKey: z.string(), description: z.string(),
  label: ruleLabelSchema, evidence: text,
})

const classRuleSchema = z.object({
  class: z.string(), description: z.string(), entryType: z.string(), conceptPrefix: z.string(), sourceTable: z.string(),
  dateColumn: z.string(), lines: z.array(lineRuleSchema), notes: z.array(z.string()),
})

const blockedSchema = z.object({ class: z.string(), description: z.string(), procedure: z.string(), reason: z.string() })
const configSchema = z.object({ number: num, description: text, account: text, rows: num })

export const postingRulesSchema = z.object({
  classes: z.array(classRuleSchema), blocked: z.array(blockedSchema), config: z.array(configSchema),
})
export type PostingRules = z.infer<typeof postingRulesSchema>

const previewLineSchema = z.object({
  order: num, configNumber: num, accountCode: text, accountDescription: text, description: z.string(),
  debit: num, credit: num, label: ruleLabelSchema, evidence: text,
})

export const postingPreviewSchema = z.object({
  class: z.string(), description: z.string(), date: z.string(), entryType: z.string(), concept: z.string(), documents: num,
  lines: z.array(previewLineSchema), totalDebits: num, totalCredits: num, hasInferredRules: z.boolean(),
  blockers: z.array(z.string()), notes: z.array(z.string()), canPost: z.boolean(),
})
export type PostingPreview = z.infer<typeof postingPreviewSchema>

export const postingResultSchema = z.object({ entryNumber: z.string(), class: z.string(), date: z.string(), documents: num, total: num })
export type PostingResult = z.infer<typeof postingResultSchema>

export const getPostingRules = (signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/postings/rules', signal }, postingRulesSchema)

export const getPostingPreview = (postingClass: string, date: string, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/postings/preview', params: { class: postingClass, date }, signal }, postingPreviewSchema)

export const postDay = (preview: PostingPreview, acceptInferred: boolean) =>
  solicitar({
    method: 'POST', url: '/api/accounting/postings',
    data: {
      clase: preview.class, fecha: preview.date.slice(0, 10), documentosEsperados: preview.documents,
      totalEsperado: preview.totalDebits, aceptarReglasInferidas: acceptInferred,
    },
  }, postingResultSchema)
