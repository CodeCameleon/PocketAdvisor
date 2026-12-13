/**
 * The settings that differ between deployments of the same image. The web container
 * writes them into /config.js when it starts (see nginx/40-pocketadvisor-runtime-config.sh),
 * and index.html loads that script before the application bundle.
 */
interface RuntimeConfig {
  apiUrl?: unknown;
}

/** The global that /config.js assigns. */
const runtimeConfigKey = '__POCKETADVISOR_CONFIG__';

/** Returns the API base URL that /config.js set, or undefined if it set none. */
export function runtimeApiUrl(): string | undefined {
  const config = (globalThis as unknown as Record<string, RuntimeConfig | undefined>)[
    runtimeConfigKey
  ];
  return typeof config?.apiUrl === 'string' && config.apiUrl !== '' ? config.apiUrl : undefined;
}
