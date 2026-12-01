import { z } from "zod";
import { solicitar } from "@/lib/http";

const reviewSchema = z.object({
  number: z.string(), reference: z.string().nullable(), fingerprint: z.string().regex(/^[a-fA-F0-9]{64}$/),
  canEdit: z.boolean(), reason: z.string().nullable(),
});
export type OpeningReferenceReview = z.infer<typeof reviewSchema>;
export interface OpeningReferenceCommand { reference: string; expectedFingerprint: string }
const endpoint = (number: string) => `/api/inventory/opening-balances/${encodeURIComponent(number)}`;
export function getOpeningReferenceReview(number: string, signal?: AbortSignal) {
  return solicitar({ method: "GET", url: `${endpoint(number)}/reference-review`, signal }, reviewSchema);
}
export function updateOpeningReference(number: string, command: OpeningReferenceCommand, signal?: AbortSignal) {
  return solicitar({ method: "PUT", url: `${endpoint(number)}/reference`, data: command, signal }, reviewSchema);
}
