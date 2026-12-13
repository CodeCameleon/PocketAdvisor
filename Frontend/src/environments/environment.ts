import { runtimeApiUrl } from './runtime-config';

/**
 * The development build, also used by the unit tests. The development server serves
 * src/runtime-config/config.js, which points to the local backend. The fallback only
 * applies where no config.js is loaded at all, such as the unit tests.
 */
export const environment = {
  apiUrl: runtimeApiUrl() ?? 'http://localhost:5078/api',
};
