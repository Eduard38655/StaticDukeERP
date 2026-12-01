// Importing modules is safe; exported stores are inspected only when clearing a session.
// Las pruebas (*.test.ts) quedan fuera: importarlas en el navegador ejecuta vitest y rompe el arranque (2026-11-06).
const modules = import.meta.glob(['../../store/*.ts', '../../Views/**/store.ts', '../**/store.ts', '!**/*.test.ts'], { eager: true })
type Resettable = { getInitialState: () => unknown; setState: (state: unknown, replace: boolean) => void }

export function resetBusinessStores() {
  for (const [path, module] of Object.entries(modules)) {
    if (path.endsWith('/useAppStore.ts')) continue
    for (const value of Object.values(module as Record<string, unknown>)) {
      const store = value as Partial<Resettable> | null
      if (store && typeof store.getInitialState === 'function' && typeof store.setState === 'function') {
        store.setState(store.getInitialState(), true)
      }
    }
  }
}
