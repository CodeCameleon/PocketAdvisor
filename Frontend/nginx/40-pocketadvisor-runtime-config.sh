#!/bin/sh
# -----------------------------------------------------------------------------
# Start-up script of the PocketAdvisor web container. The nginx entrypoint runs
# every script of /docker-entrypoint.d before nginx starts.
#
# The image is the same in every environment, only API_URL differs, so the two
# files that depend on it are written here instead of in the image build:
#   - /etc/nginx/conf.d/default.conf: the server configuration, whose
#     Content-Security-Policy allows exactly this API (connect-src),
#   - /usr/share/nginx/runtime/config.js: the runtime configuration that
#     index.html loads before the Angular bundle.
#
# A missing or malformed API_URL stops the container, so a misconfigured
# deployment never becomes ready instead of serving a frontend that calls
# the wrong backend.
# -----------------------------------------------------------------------------
set -eu

template=/etc/nginx/pocketadvisor/default.conf.template
server_config=/etc/nginx/conf.d/default.conf
runtime_config=/usr/share/nginx/runtime/config.js

api_url="${API_URL:-}"

# An absolute http(s) URL without a trailing slash, made only of characters that are
# safe both inside the JavaScript string and as a sed replacement.
if ! printf '%s' "${api_url}" | grep -Eq '^https?://[A-Za-z0-9._~:/-]+$' \
  || [ "${api_url%/}" != "${api_url}" ]; then
  echo "$0: API_URL must be an absolute http(s) URL without a trailing slash, got '${api_url}'." >&2
  exit 1
fi

sed "s|\${API_URL}|${api_url}|g" "${template}" > "${server_config}"
printf 'window.__POCKETADVISOR_CONFIG__ = Object.freeze({ apiUrl: "%s" });\n' "${api_url}" > "${runtime_config}"

echo "$0: runtime configuration written for API_URL ${api_url}"
