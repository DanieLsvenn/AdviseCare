/**
 * Fired on window after records change outside a list (an import, a consent
 * request sent from a form above the list): lists on the page listen to it
 * and reload, so new records show without a page refresh.
 */
export const RECORDS_CHANGED_EVENT = "advisecare:records-changed";

export function announceRecordsChanged() {
  window.dispatchEvent(new Event(RECORDS_CHANGED_EVENT));
}
