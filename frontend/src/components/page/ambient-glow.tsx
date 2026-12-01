export function AmbientGlow() {
  return (
    <div
      aria-hidden
      className="pointer-events-none absolute inset-0 -z-10"
      style={{
        backgroundImage: [
          "radial-gradient(48rem 34rem at 50% 38%, color-mix(in srgb, var(--accent) 30%, transparent), transparent 70%)",
          "radial-gradient(30rem 24rem at 85% 100%, color-mix(in srgb, var(--accent) 14%, transparent), transparent 70%)",
        ].join(", "),
      }}
    />
  );
}
