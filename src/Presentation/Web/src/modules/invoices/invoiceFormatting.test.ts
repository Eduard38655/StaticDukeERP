import { expect, it } from "vitest";
import { formatInvoiceDate } from "./invoiceFormatting";

it("preserves the invoice calendar date for date-only and midnight values", () => {
  for (const value of ["2026-10-16", "2026-10-16T00:00:00", "2026-10-16T00:00:00Z"]) {
    expect(formatInvoiceDate(value)).toBe("16/10/2026");
  }
  expect(formatInvoiceDate("invalid")).toBe("invalid");
});
