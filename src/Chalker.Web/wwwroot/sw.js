// Chalker's service worker (ADR 0027): shows the notifications the server pushes and opens the app when one is
// tapped. It caches nothing and holds no text: the server sends it already written.
self.addEventListener('push', (event) => {
  const { title, body, url } = event.data.json();
  event.waitUntil(self.registration.showNotification(title, { body, icon: '/assets/icons/icon-192.png', data: { url } }));
});

// Brings forward the window already on the page the notification names, else opens one.
const open = async (path) => {
  const url = new URL(path, self.location.origin).href;
  const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
  const there = windows.find((window) => window.url === url);
  return there ? there.focus() : self.clients.openWindow(url);
};

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  event.waitUntil(open(event.notification.data.url));
});
