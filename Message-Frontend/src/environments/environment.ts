// Production build: the app is served by nginx, which proxies /api and /ChatHub to the
// backend, so relative URLs work on any host.
export const environment = {
  apiUrl: '/api',
  hubUrl: '/ChatHub',
};
