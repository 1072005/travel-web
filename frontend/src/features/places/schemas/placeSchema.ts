import { z } from 'zod'
export const categories = ['景點', '餐廳', '購物', '住宿', '交通', '運動', '其他'] as const
export const statuses = {
  Proposed: '提議中',
  Confirmed: '已確認',
  Visited: '已造訪',
  Skipped: '略過',
}
const link = z
  .url({ protocol: /^https?$/ })
  .max(2048)
  .nullable()
export const schema = z
  .object({
    name: z.string().trim().min(1).max(200),
    category: z.enum(categories),
    status: z.enum(['Proposed', 'Confirmed', 'Visited', 'Skipped']),
    address: z.string().max(500).nullable(),
    description: z.string().max(4000).nullable(),
    latitude: z.number().min(-90).max(90).nullable(),
    longitude: z.number().min(-180).max(180).nullable(),
    estimatedCost: z.number().nonnegative().nullable(),
    currency: z
      .string()
      .regex(/^[A-Z]{3}$/)
      .nullable(),
    durationMinutes: z.number().int().positive().nullable(),
    openingHoursNote: z.string().max(1000).nullable(),
    mapUrl: link,
    websiteUrl: link,
  })
  .refine((v) => v.estimatedCost === null || v.currency, { path: ['currency'] })
export type Data = z.infer<typeof schema>
export function blank(): Data {
  return {
    name: '',
    category: '景點',
    status: 'Proposed',
    description: null,
    address: null,
    latitude: null,
    longitude: null,
    estimatedCost: null,
    currency: null,
    durationMinutes: null,
    openingHoursNote: null,
    mapUrl: null,
    websiteUrl: null,
  }
}
export type ImageItem = { id: string; sortOrder: number; isCover: boolean; altText: string }
export type Place = {
  editor?: string | null
  id: string
  data: Data
  version: string
  updatedAt: string
  images: ImageItem[]
}
