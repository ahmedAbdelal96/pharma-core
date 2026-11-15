# PharmaCore frontend component architecture

This reference follows the approved architecture and the actual current paths.

## Application structure

    frontend/src/
    ├── app/
    │   ├── layouts/
    │   ├── providers/
    │   └── router/
    ├── modules/
    │   └── <feature>/
    │       ├── pages/
    │       ├── components/
    │       ├── hooks/
    │       ├── services/
    │       ├── types/
    │       ├── routes.tsx
    │       └── index.ts
    ├── common/
    │   ├── api/
    │   ├── components/ui/
    │   ├── guards/
    │   ├── types/
    │   └── utils/
    ├── App.tsx
    └── main.tsx

Do not create empty future modules. A page owns route composition for its module but stays thin; feature state/query logic belongs in hooks and API calls belong in module services through common/api/api-client.

## Imports

- Shared UI: @/common/components/ui/.
- Class merge helper: @/common/utils/cn.
- Shared API/types: @/common/api/ and @/common/types/.
- A module may import its own private files.
- Cross-module imports may use an explicit public index.ts contract; never import another module's private pages, components, hooks, services, or types.
- Avoid circular dependencies. The repository architecture check validates alias/relative private imports and cycles.

## Server state

Use TanStack Query for API data, stable query keys, loading/error states, and invalidation after approved mutations. Do not copy server state into a global store.

## UI primitives

Use shadcn/ui primitives from common/components/ui and the existing Tailwind tokens. Add a primitive only when the current task needs it. Keep reusable components generic; keep feature meaning inside the owning module.

## Contract and safety

Use typed DTOs that match the backend. Handle ProblemDetails through ApiError and preserve the correlation trace ID. Do not calculate authoritative stock, money, profit, expiry decisions, or permissions in React.

