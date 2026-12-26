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

// « Déconnecter » an app (#854). The icon on the row opens the question in a dialog instead of the page. The answer is
// fetched: a redirect is the success, and Profil opens on its message; anything else leaves the dialog open with the
// error, and nothing has changed. Without the script the icon is a link to the same question as a page.
{
  // One dialog per connected app (#862): the icon names its app, the dialog of that app opens.
  let opener = null;
  for (const dialog of document.querySelectorAll('[data-disconnect-dialog]')) {
    if (typeof dialog.showModal !== 'function') break;
    const form = dialog.querySelector('[data-disconnect-form]');
    const error = dialog.querySelector('[data-disconnect-error]');
    document.addEventListener('click', (event) => {
      const link = event.target.closest?.('[data-disconnect-open]');
      if (!link || link.dataset.disconnectOpen !== dialog.dataset.disconnectDialog) return;
      event.preventDefault();
      opener = link;
      error.hidden = true;
      dialog.showModal();
      dialog.querySelector('[data-disconnect-cancel]').focus();
    });
    dialog.addEventListener('click', (event) => {
      if (event.target === dialog || event.target.closest('[data-disconnect-cancel]')) {
        dialog.close();
      }
    });
    dialog.addEventListener('close', () => opener?.focus());
    form.addEventListener('submit', async (event) => {
      event.preventDefault();
      error.hidden = true;
      try {
        const response = await fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin' });
        if (response.redirected) {
          window.location.assign(response.url);
          return;
        }
        // Read only since this page was opened (#1139): the page says so, and no longer offers it.
        if (response.headers.has(READ_ONLY)) {
          window.location.reload();
          return;
        }
      } catch {
        // The error below is the answer.
      }
      error.hidden = false;
    });
  }
}

// Resetting the account (#554). The profile's button opens the dialog instead of the page; « Tout effacer » turns on
// once the word shown is typed, any case, spaces around ignored. The server checks the word again. « Annuler »,
// Escape and the backdrop close it, and delete nothing.
{
  const dialog = document.querySelector('[data-reset-dialog]');
  if (dialog && typeof dialog.showModal === 'function') {
    const input = dialog.querySelector('[data-reset-word]');
    const submit = dialog.querySelector('[data-reset-submit]');
    const check = () => {
      submit.disabled = input.value.trim().toUpperCase() !== input.dataset.resetWord;
    };
    input.addEventListener('input', check);
    let opener = null;
    document.addEventListener('click', (event) => {
      const link = event.target.closest?.('[data-reset-open]');
      if (!link) return;
      event.preventDefault();
      opener = link;
      input.value = '';
      check();
      dialog.showModal();
      input.focus();
    });
    dialog.addEventListener('click', (event) => {
      // A tap on the backdrop is a click on the dialog itself.
      if (event.target === dialog || event.target.closest('[data-reset-cancel]')) {
        dialog.close();
      }
    });
    dialog.addEventListener('close', () => opener?.focus());
  }

  // Once the account is gone, what this device kept for it goes too: the server's Clear-Site-Data says the same,
  // this covers a browser that ignores it. The notifications of this device stop.
  if (document.querySelector('[data-reset-done]')) {
    window.caches?.delete('chalker-pages');
    window.indexedDB?.deleteDatabase('chalker');
    forgetDrafts();
    deviceSubscription().then((subscription) => subscription?.unsubscribe()).catch(() => {});
  }
}
