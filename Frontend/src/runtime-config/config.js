// The runtime configuration of the development server (ng serve) and of development builds.
// In the web image, nginx serves the config.js that the container writes at start-up from
// its API_URL environment variable instead (see nginx/40-pocketadvisor-runtime-config.sh).
window.__POCKETADVISOR_CONFIG__ = Object.freeze({ apiUrl: 'http://localhost:5078/api' });
