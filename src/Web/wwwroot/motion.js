// Motion that CSS alone cannot do. Everything here is skipped when the system asks for reduced motion.
//  1. The "moving background" preference, set on <html> before the first paint.
//  2. Menus and panels built on the popover attribute close when something inside them is chosen.
//  3. MudBlazor removes a dialog, menu or snackbar from the page at once. The removed element is shown again for a
//     moment, out of reach of the pointer, keyboard and screen readers, while it plays its opening motion backwards.
(() => {
  const KEY = 'vendora-motion';
  const root = document.documentElement;
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');

  const apply = still => {
    if (still) root.dataset.motion = 'still'; else delete root.dataset.motion;
  };
  try { apply(localStorage.getItem(KEY) === 'still'); } catch {}
  window.addEventListener('storage', event => {
    if (event.key === KEY) apply(event.newValue === 'still');
  });

  document.addEventListener('click', event => {
    const target = event.target instanceof Element ? event.target : null;
    if (!target) return;
    if (target.closest('[data-motion-toggle]')) {
      const still = root.dataset.motion !== 'still';
      apply(still);
      try { localStorage.setItem(KEY, still ? 'still' : 'moving'); } catch {}
    }
    if (target.closest('[popover] a, [popover] [data-close]')) {
      document.querySelectorAll('[popover]:popover-open').forEach(panel => panel.hidePopover());
    }
  });

  // ---- Closing motion for MudBlazor surfaces ----

  const LEAVE = 'cubic-bezier(.4, 0, .9, .6)';
  const SHRINK = { transform: 'translateY(24px) scale(.96)', opacity: 0 };
  // Scroll positions are lost when an element leaves the page, so remember them to redraw the same view.
  const scrolled = new WeakMap();
  document.addEventListener('scroll', event => {
    if (event.target instanceof Element) scrolled.set(event.target, event.target.scrollTop);
  }, { capture: true, passive: true });

  const leave = (element, to, duration, from = {}) => {
    if (!element) return Promise.resolve();
    element.style.animation = 'none';
    element.style.transition = 'none';
    return element.animate([from, to], { duration, easing: LEAVE, fill: 'forwards' }).finished;
  };

  const replay = (element, parent, animations) => {
    element.inert = true;
    element.setAttribute('aria-hidden', 'true');
    element.classList.add('leaving');
    element.removeAttribute('id');
    parent.append(element);
    [element, ...element.querySelectorAll('*')].forEach(node => {
      if (scrolled.has(node)) node.scrollTop = scrolled.get(node);
      if (node !== element && node.id) node.removeAttribute('id');
    });
    Promise.allSettled(animations()).then(() => element.remove());
  };

  const closeDialog = container => {
    const dialog = container.querySelector('.mud-dialog');
    // The cart panel has already played its own closing motion (see cart.js).
    if (!dialog || dialog.classList.contains('cart-drawer--closing')) return;
    const to = dialog.matches('.cart-drawer') ? { transform: 'translateX(60%)', opacity: 0 }
      : dialog.matches('.cart-sheet') ? { transform: 'translateY(100%)' }
      : SHRINK;
    replay(container, document.body, () => [
      leave(dialog, to, dialog.matches('.cart-drawer, .cart-sheet') ? 340 : 220),
      leave(container.querySelector('.mud-overlay'), { opacity: 0 }, 260)
    ]);
  };

  // MudBlazor keeps the outer element of a menu or select and removes its content and position, so the menu is redrawn
  // where it was last seen.
  const placed = new WeakMap();
  const closePopover = (popover, content) => {
    if (!placed.has(popover)) return;
    const copy = popover.cloneNode(false);
    copy.style.cssText = placed.get(popover);
    copy.classList.add('mud-popover-open');
    copy.append(content);
    placed.delete(popover);
    replay(copy, document.body, () => [
      leave(copy, { opacity: 0, clipPath: 'inset(0 0 100% 0 round 24px)' }, 180, { clipPath: 'inset(-32px -32px -48px round 24px)' })
    ]);
  };

  const snackbars = new Map();
  const rememberSnackbars = () => {
    snackbars.clear();
    document.querySelectorAll('.mud-snackbar:not(.leaving)').forEach(snackbar => {
      const box = snackbar.parentElement.getBoundingClientRect();
      snackbars.set(snackbar, { left: box.left + snackbar.offsetLeft, top: box.top + snackbar.offsetTop, width: snackbar.offsetWidth });
    });
  };
  const closeSnackbar = snackbar => {
    const { left, top, width } = snackbars.get(snackbar);
    snackbar.style.cssText = `position: fixed; z-index: 1500; margin: 0; left: ${left}px; top: ${top}px; width: ${width}px;`;
    replay(snackbar, document.body, () => [leave(snackbar, { translate: '0 64px', opacity: 0 }, 240)]);
  };

  const inside = (node, selector) => node.matches(selector) ? [node] : [...node.querySelectorAll(selector)];

  new MutationObserver(records => {
    if (reduced.matches) return;
    let snackbarsChanged = false;
    for (const record of records) {
      if (record.type === 'attributes') {
        const popover = record.target;
        if (popover.matches('.mud-popover-open:not(.leaving)') && popover.style.top) placed.set(popover, popover.style.cssText);
        continue;
      }
      for (const node of record.addedNodes) {
        if (node instanceof Element && !node.classList.contains('leaving') && inside(node, '.mud-snackbar').length) snackbarsChanged = true;
      }
      for (const node of record.removedNodes) {
        if (!(node instanceof Element) || node.classList.contains('leaving') || node.isConnected) continue;
        if (node.matches('.mud-dialog-container')) closeDialog(node);
        else if (record.target.matches?.('.mud-popover:not(.mud-popover-open, .leaving)')) closePopover(record.target, node);
        else for (const snackbar of inside(node, '.mud-snackbar')) {
          if (snackbars.has(snackbar)) closeSnackbar(snackbar);
          snackbarsChanged = true;
        }
      }
    }
    if (snackbarsChanged) rememberSnackbars();
  }).observe(document, { childList: true, subtree: true, attributes: true, attributeFilter: ['style'] });
})();
