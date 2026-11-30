export function parseNominal(raw: string): number | null {
  const digits = raw.replace(/\D/g, "");
  if (!digits) return null;
  const n = Number(digits);
  return Number.isSafeInteger(n) ? n : null;
}

function group(digits: string): string {
  return digits.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
}

export function formatNominalInput(n: number | null): string {
  if (n === null) return "";
  return group(String(n));
}

/** Keeps what the user typed as a masked string; a lone "-" stays so a negative number can be started. */
export function maskNominal(raw: string, allowNegative = false): string {
  const digits = raw.replace(/\D/g, "").replace(/^0+(?=\d)/, "");
  const neg = allowNegative && raw.trim().startsWith("-");
  if (!digits) return neg ? "-" : "";
  return (neg ? "-" : "") + group(digits);
}

export function parseSignedNominal(masked: string): number | null {
  const n = parseNominal(masked);
  if (n === null) return null;
  return masked.trim().startsWith("-") ? -n : n;
}
