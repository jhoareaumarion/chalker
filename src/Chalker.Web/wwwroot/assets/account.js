// What concerns this device and its athlete: notifications and signing out.

// Notifications (ADR 0027). Their page holds the texts and the forms; this asks the browser, then posts them.
// The profile's row holds the texts alone.
// The subscription of this device, if it has one.
const deviceSubscription = async () => {
  const registration = await navigator.serviceWorker?.getRegistration();
  return (await registration?.pushManager?.getSubscription()) ?? null;
};

{
  const section = document.querySelector('[data-push]');
  if (section) {
    const subscribe = section.querySelector('[data-push-subscribe]');
    const unsubscribe = section.querySelector('[data-push-unsubscribe]');
    const show = (state) => {
      for (const text of section.querySelectorAll('[data-push-state]')) {
        text.hidden = text.dataset.pushState !== state;
      }
      if (subscribe) {
        subscribe.hidden = !(state === 'off' || state === 'failed');
        unsubscribe.hidden = state !== 'on';
      }
      const test = document.querySelector('[data-push-test]');
      if (test) {
        test.hidden = state !== 'on';
      }
      section.hidden = false;
    };

    // On means: allowed, subscribed here, and known to the server as this athlete's.
    const current = async () => {
      if (!('serviceWorker' in navigator) || !('PushManager' in window) || !('Notification' in window)) {
        return 'unsupported';
      }
      if (Notification.permission === 'denied') {
        return 'denied';
      }
      const subscription = await deviceSubscription();
      const known = [...section.querySelectorAll('[data-push-endpoint]')].map((item) => item.dataset.pushEndpoint);
      return Notification.permission === 'granted' && known.includes(subscription?.endpoint) ? 'on' : 'off';
    };
    current().then(show, () => show('failed'));

    subscribe?.addEventListener('submit', async (event) => {
      event.preventDefault();
      try {
        // Asked first: the browser only allows it straight after the press.
        if ((await Notification.requestPermission()) !== 'granted') {
          show(Notification.permission === 'denied' ? 'denied' : 'off');
          return;
        }
        await navigator.serviceWorker.register('/sw.js');
        const registration = await navigator.serviceWorker.ready;
        // A fresh subscription each time, so a phone that changed hands stops receiving for its former athlete.
        const previous = await registration.pushManager.getSubscription();
        await previous?.unsubscribe();
        const key = atob(section.dataset.publicKey.replaceAll('-', '+').replaceAll('_', '/'));
        const subscription = await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: Uint8Array.from(key, (character) => character.charCodeAt(0)),
        });
        const { endpoint, keys } = subscription.toJSON();
        subscribe.elements.endpoint.value = endpoint;
        subscribe.elements.p256dh.value = keys.p256dh;
        subscribe.elements.auth.value = keys.auth;
        subscribe.elements.replaces.value = previous?.endpoint ?? '';
        subscribe.submit();
      } catch {
        show('failed');
      }
    });

    unsubscribe?.addEventListener('submit', async (event) => {
      event.preventDefault();
      const subscription = await deviceSubscription();
      unsubscribe.elements.endpoint.value = subscription?.endpoint ?? '';
      await subscription?.unsubscribe();
      unsubscribe.submit();
    });
  }

  // Signing out needs the server. It erases the pages kept on the phone (#192), also turns this device's
  // notifications off, and never waits long for that.
  for (const form of document.querySelectorAll('form[data-signout]')) {
    // A live region only here: on every page, it would be the first one a reader or a test finds.
    form.querySelector('[data-signout-offline]').setAttribute('role', 'alert');
    // Changes not yet sent are lost by signing out: it is said first, and can be cancelled (#195).
    const warn = () => {
      if (form.querySelector('[data-signout-unsent]')) return;
      form.append(form.querySelector('[data-signout-unsent-template]').content.cloneNode(true));
      const warning = form.querySelector('[data-signout-unsent]');
      warning.querySelector('[data-signout-cancel]').addEventListener('click', () => warning.remove());
    };
    form.addEventListener('submit', async (event) => {
      event.preventDefault();
      const anyway = event.submitter?.hasAttribute('data-signout-anyway');
      if (!anyway && (await window.chalkerOutbox?.count().catch(() => 0)) > 0) {
        warn();
        return;
      }
      const offline = form.querySelector('[data-signout-offline]');
      offline.hidden = true;
      try {
        // A public page the service worker does not answer for: it says whether the server can be reached.
        await fetch('/offline', { cache: 'no-store', signal: AbortSignal.timeout(5000) });
      } catch {
        offline.hidden = false;
        return;
      }
      const forget = async () => {
        const subscription = await deviceSubscription();
        if (subscription) {
          const field = document.createElement('input');
          field.type = 'hidden';
          field.name = 'pushEndpoint';
          field.value = subscription.endpoint;
          form.append(field);
          await subscription.unsubscribe();
        }
      };
      try {
        // The server's Clear-Site-Data says the same; this covers a browser that ignores it.
        await window.caches?.delete('chalker-pages');
        window.indexedDB?.deleteDatabase('chalker');
        forgetDrafts();
        await Promise.race([forget(), new Promise((done) => setTimeout(done, 2000))]);
      } finally {
        form.submit();
      }
    });
  }
}
