/**
 * The query string as it is right now. URL-state handlers build the next URL on this rather than on the params of the
 * last render: after a first change the router has already navigated, but the page may not have re-rendered yet, so a
 * second quick change (tap, tap) computed from the render would silently drop the first one.
 */
export function liveSearchParams(): URLSearchParams {
  return new URLSearchParams(globalThis.location?.search ?? '')
}
