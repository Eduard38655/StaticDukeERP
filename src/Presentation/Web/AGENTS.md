# Web Client Guidelines

The root `AGENTS.md` applies here as well; this file adds only Web-specific rules.

## Structure

React 19 + Vite + TypeScript (strict), Tailwind v4, Axios, Zod and Zustand. Business UI lives under `src/Views/<area>` (with `api/`, `components/`, `lib/`, `pages/`); newer Zod contracts and pure business logic live under `src/modules/<name>` with their Vitest files beside them. Zustand stores live in `src/store` and shared types in `src/Types`.

## Rules

- Maintain the handwritten clients under `src/api/` and their Zod contracts. The static demo validates local responses against those contracts.
- Use the project's SlimSelect component (`components/ui/SearchableSelect.tsx`) for relational or searchable selections instead of native `<select>`. If the entity can be created from the current workflow, add a labeled creation action inside the dropdown and auto-select the new entity after saving.
- PascalCase component filenames (for example, `TechnicalStatusPage.tsx`) and `useCamelCase` hooks and stores.

## Checks

While iterating, run a single test file with `npm --prefix src/Presentation/Web run test -- <path-or-pattern>`. The full `build`/`test`/`lint:web` run happens once at the end, as described in the root file.
