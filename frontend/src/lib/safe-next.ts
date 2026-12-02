export function safeNext(next: string | null): string {
  if (!next) return "/";
  try {
    const u = new URL(next, window.location.origin);
    if (u.origin !== window.location.origin) return "/";
    const result = u.pathname + u.search + u.hash;
    // Dot segments ("/.//evil") normalise to a protocol-relative "//evil": reject anything
    // that does not start with exactly one slash followed by a non-slash character.
    return /^\/(?![/\\])/.test(result) ? result : "/";
  } catch {
    return "/";
  }
}

export function withNext(path: string, next: string | null): string {
  if (!next) return path;
  const safe = safeNext(next);
  return safe === "/" ? path : `${path}?next=${encodeURIComponent(safe)}`;
}
