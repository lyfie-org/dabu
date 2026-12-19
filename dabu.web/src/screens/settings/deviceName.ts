const browsers: [RegExp, string][] = [
  [/Edg(A|iOS)?\//, 'Edge'],
  [/OPR\//, 'Opera'],
  [/(Firefox|FxiOS)\//, 'Firefox'],
  [/(Chrome|CriOS)\//, 'Chrome'],
  [/Version\/[\d.]+.*Safari\//, 'Safari'],
];

const systems: [RegExp, string][] = [
  [/iPhone|iPad/, 'iOS'],
  [/Android/, 'Android'],
  [/Windows/, 'Windows'],
  [/Mac OS X/, 'macOS'],
  [/CrOS/, 'ChromeOS'],
  [/Linux/, 'Linux'],
];

function firstMatch(patterns: [RegExp, string][], userAgent: string) {
  return patterns.find(([pattern]) => pattern.test(userAgent))?.[1];
}

export function deviceName(userAgent: string | null): string {
  if (!userAgent) {
    return 'Unknown browser';
  }

  const browser = firstMatch(browsers, userAgent);
  const system = firstMatch(systems, userAgent);
  if (browser && system) {
    return `${browser} on ${system}`;
  }

  return browser ?? system ?? 'Unknown browser';
}
