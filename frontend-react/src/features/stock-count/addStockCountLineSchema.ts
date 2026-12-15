import { z } from "zod";

export const addStockCountLineSchema = z.object({
  countedQuantity: z
    .number({ error: "Enter the physical quantity counted." })
    .int("Quantity must be a whole number.")
    .min(0, "Quantity cannot be negative.")
    .max(2_147_483_647, "Quantity exceeds the supported limit."),
  notes: z.string().trim().min(1, "Enter observation notes."),
});

export type AddStockCountLineFormValues = z.infer<
  typeof addStockCountLineSchema
>;
