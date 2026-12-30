/**
 * Scalar's own sign-in with a popup, as its Authorize button does. `@scalar/api-client` doesn't export it, so
 * `vite.config.ts` points these names at the files, and the build fails should they move.
 */
declare module 'scalar-oauth/oauth' {
  export const authorizeOauth2: (
    flows: Record<string, any>,
    type: string,
    selectedScopes: string[],
    server: unknown,
    proxyUrl: string,
    environmentVariables?: Record<string, string>,
    customFetch?: typeof fetch,
  ) => Promise<[Error, null] | [null, { accessToken: string; refreshToken?: string }]>
}
declare module 'scalar-oauth/fetch-openid-connect-discovery' {
  export const fetchOpenIDConnectDiscovery: (url: string, proxyUrl: string, customFetch?: typeof fetch) => Promise<[Error, null] | [null, unknown]>
}
declare module 'scalar-oauth/openid-discovery-to-flows' {
  export const openIDDiscoveryToFlows: (discovery: any) => Record<string, any>
}
