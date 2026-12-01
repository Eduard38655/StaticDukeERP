import { z } from "zod";
import { solicitar } from "@/lib/http";

export type CancellationKind = "purchaseOrders" | "cashReconciliation";
const endpoints: Record<CancellationKind, string> = {
  purchaseOrders: "/api/purchasing/orders",
  cashReconciliation: "/api/cash-reconciliations",
};
const reviewBaseSchema = z.object({
  number: z.string(),
  branchId: z.number().int().nullable(),
  rawStatus: z.number().int(),
  fingerprint: z.string().regex(/^[a-fA-F0-9]{64}$/),
  canCancel: z.boolean(),
  reason: z.string().nullable(),
});
const orderReviewSchema = reviewBaseSchema.extend({
  orderStatus: z.number().int().nullable(),
  linkedPurchase: z.string().nullable(),
  processed: z.string().nullable(),
  hasReceivedLines: z.boolean(),
});
const cashReviewSchema = reviewBaseSchema.extend({
  affectedDocuments: z.array(z.object({ source: z.string(), count: z.number().int().nonnegative() })),
});
const resultBaseSchema = z.object({
  number: z.string(), date: z.string(), reason: z.string(), rawStatus: z.literal(1),
});
const orderResultSchema = resultBaseSchema.extend({ reviewState: orderReviewSchema });
const cashResultSchema = resultBaseSchema.extend({ reviewState: cashReviewSchema });

export type CancellationReview = z.infer<typeof orderReviewSchema> | z.infer<typeof cashReviewSchema>;
export type CancellationResult = z.infer<typeof orderResultSchema> | z.infer<typeof cashResultSchema>;
export interface CancellationCommand {
  date: string;
  reason: string;
  expectedFingerprint: string;
  expectedBranchId: number;
}

export function getCancellationReview(kind: CancellationKind, number: string, signal?: AbortSignal): Promise<CancellationReview> {
  const config = { method: "GET", url: `${endpoints[kind]}/${encodeURIComponent(number)}/review-state`, signal };
  return kind === "purchaseOrders" ? solicitar(config, orderReviewSchema) : solicitar(config, cashReviewSchema);
}

export function cancelOperationalDocument(kind: CancellationKind, number: string, command: CancellationCommand, signal?: AbortSignal): Promise<CancellationResult> {
  const config = { method: "POST", url: `${endpoints[kind]}/${encodeURIComponent(number)}/cancel`, data: command, signal };
  return kind === "purchaseOrders" ? solicitar(config, orderResultSchema) : solicitar(config, cashResultSchema);
}
