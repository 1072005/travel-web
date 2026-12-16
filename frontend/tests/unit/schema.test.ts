import { test, expect } from 'vitest'
import { blank, schema } from '../../src/features/places/schemas/placeSchema'
test('validate form', () => {
  const data = { ...blank(), name: '大阪' }
  expect(schema.safeParse(data).success).toBe(true)
  for (const invalid of [
    { name: ' ' },
    { estimatedCost: 20 },
    { latitude: -91 },
    { websiteUrl: 'javascript:alert(1)' },
  ])
    expect(schema.safeParse({ ...data, ...invalid }).success).toBe(false)
})
