import { z } from "zod";
import { solicitar } from "@/lib/http";
import type { AccountType, OperationResponse } from "@/api/Banks";

const createResponseSchema = z.object({
  message: z.string(),
  success: z.boolean(),
  typeId: z.number().nullable(),
});

const operationSchema = z.object({
  message: z.string(),
  success: z.boolean(),
});

export function createAccountType(data: AccountType) {
  return solicitar(
    { method: "POST", url: "/api/banks/account-types", data },
    createResponseSchema,
  );
}

export function updateBankAccountType(
  typeId: number,
  data: AccountType,
): Promise<OperationResponse> {
  return solicitar(
    { method: "PUT", url: `/api/banks/account-types/${typeId}`, data },
    operationSchema,
  );
}

export function deleteAccountType(typeId: number): Promise<OperationResponse> {
  return solicitar(
    { method: "DELETE", url: `/api/banks/account-types/${typeId}` },
    operationSchema,
  );
}
