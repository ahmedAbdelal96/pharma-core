# __Names__ module

> One paragraph: what business capability this module owns and what it deliberately does NOT own.

## Structure
- `__names-kebab__.controller.ts` - HTTP only (DTO in, DTO out, access policy, Swagger).
- `__names-kebab__.service.ts` - business rules, state transitions, transactions, audit.
- `__names-kebab__.repository.ts` - the only place that knows how data is stored.
- `dto/` - request and response contracts. `entities/` - persisted shape.
- `__names-kebab__.errors.ts` / `__names-kebab__.permissions.ts` - stable error codes and permission codes.

## Endpoints
| Method | Path | Permission | Notes |
|---|---|---|---|
| GET | /api/v1/__names-kebab__ | `__names-kebab__:read` | paginated, filter by `status`, sort by whitelisted keys |
| GET | /api/v1/__names-kebab__/:id | `__names-kebab__:read` | |
| POST | /api/v1/__names-kebab__ | `__names-kebab__:create` | audited |
| PATCH | /api/v1/__names-kebab__/:id | `__names-kebab__:update` | requires current `version`; audited with field changes |
| DELETE | /api/v1/__names-kebab__/:id | `__names-kebab__:delete` | soft delete; audited |

## Business rules
- (RULE-1) ...

## Error codes
See `__names-kebab__.errors.ts`. Frontend translates by `code`.

## Dependencies on other modules
Only through their exported services. None yet.
