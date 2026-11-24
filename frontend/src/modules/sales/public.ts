// Public cross-module read contract. Keep this entrypoint independent from
// sales route registration so other modules do not create a route cycle when
// they need the active POS store context.
export { usePosContext } from './hooks/use-sales'
