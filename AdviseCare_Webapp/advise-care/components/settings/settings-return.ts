/**
 * Settings is a page of its own (like a desktop app's preferences): the link
 * that opens it remembers where the user was, and "Back" returns there.
 */
export const SETTINGS_RETURN_KEY = "advisecare:settings-return";

export function rememberSettingsReturn(path: string) {
  try {
    if (!path.startsWith("/settings")) sessionStorage.setItem(SETTINGS_RETURN_KEY, path);
  } catch {
    // Storage blocked (private mode): Back falls back to the workspace home.
  }
}

export function readSettingsReturn(): string | null {
  try {
    const path = sessionStorage.getItem(SETTINGS_RETURN_KEY);
    // Only same-app paths, never a full URL.
    return path && path.startsWith("/") && !path.startsWith("//") ? path : null;
  } catch {
    return null;
  }
}
