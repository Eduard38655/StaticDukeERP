import type { AccountConfiguration } from './accountingReadApi'

export function filterAccountConfigurations(items: AccountConfiguration[], search: string) {
  const query = search.trim().toLocaleLowerCase('es')
  return items.filter((item) => [item.code, item.description, item.inventoryAccountCode,
    item.inventoryAccountDescription, item.costAccountCode, item.costAccountDescription]
    .some((value) => String(value ?? '').toLocaleLowerCase('es').includes(query)))
}
