const secondsPerMinute = 60;

export function formatCountdown(seconds: number): string {
  const minutes = Math.floor(seconds / secondsPerMinute);
  const rest = String(seconds % secondsPerMinute).padStart(2, '0');

  return `${String(minutes)}:${rest}`;
}
