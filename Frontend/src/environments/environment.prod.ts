import { runtimeApiUrl } from './runtime-config';

const apiUrl = runtimeApiUrl();

// A production bundle has no built-in API URL: the same image runs in every environment,
// and the container sets the URL at start-up. A missing value fails loudly here, instead
// of the application quietly calling a wrong backend.
if (apiUrl === undefined) {
  throw new Error('config.js did not set apiUrl, so the API URL of this deployment is unknown.');
}

/** The production build. */
export const environment = {
  apiUrl,
};
