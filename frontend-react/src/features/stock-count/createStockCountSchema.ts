import { z } from "zod";

export const createStockCountSchema = z.object({
  warehouseId: z
    .string()
    .regex(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i,
      "Select a valid warehouse.",
    )
    .refine(
      (value) => value !== "00000000-0000-0000-0000-000000000000",
      "Select a valid warehouse.",
    ),
  reference: z.string().trim().min(1, "Enter a reference."),
});

export type CreateStockCountFormValues = z.infer<typeof createStockCountSchema>;
