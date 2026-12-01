import { z } from 'zod'
import { solicitar } from '@/lib/http'

const num = z.coerce.number().pipe(z.number().finite())

const lineSchema = z.object({ code: z.string(), description: z.string().nullable().transform((value) => value ?? ''), level: num, type: num, amount: num })
const sectionSchema = z.object({ key: z.string(), title: z.string(), lines: z.array(lineSchema), total: num })

export const incomeStatementSchema = z.object({
  generatedAt: z.string(), from: z.string(), to: z.string(), level: num, sections: z.array(sectionSchema),
  grossProfit: num, netIncome: num, warnings: z.array(z.string()),
})
export type IncomeStatement = z.infer<typeof incomeStatementSchema>

export const balanceSheetSchema = z.object({
  generatedAt: z.string(), asOf: z.string(), level: num, sections: z.array(sectionSchema), accumulatedResult: num,
  totalAssets: num, totalLiabilitiesAndEquity: num, difference: num, warnings: z.array(z.string()),
})
export type BalanceSheet = z.infer<typeof balanceSheetSchema>
export type StatementSection = z.infer<typeof sectionSchema>

export const getIncomeStatement = (from: string, to: string, level: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/income-statement', params: { from, to, level }, signal }, incomeStatementSchema)

export const getBalanceSheet = (asOf: string, level: number, signal?: AbortSignal) =>
  solicitar({ method: 'GET', url: '/api/accounting/reports/balance-sheet', params: { asOf, level }, signal }, balanceSheetSchema)
