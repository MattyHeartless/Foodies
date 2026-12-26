// Google Analytics 4. Does nothing unless NEXT_PUBLIC_GA_ID was set when the frontend was built.
// Never send phones, emails, names or dish notes.
const GA_ID = process.env.NEXT_PUBLIC_GA_ID;
type GtagWindow = Window & { dataLayer?: unknown[]; gtag?: (...args: unknown[]) => void } & Record<string, unknown>;

// Staff screens are not measured, so kitchen use does not inflate the numbers.
export const isStaffPath = (path: string) => /^\/(admin|plataforma)(\/|$)/.test(path);

export const analyticsEnabled = !!GA_ID;
export const OPEN_CONSENT = 'foodies:cookies';
const CONSENT_KEY = 'foodies.consent';
let memory: string | null = null; // For browsers that block storage.
export function getConsent() { try { return localStorage.getItem(CONSENT_KEY) ?? memory; } catch { return memory; } }
export function setConsent(value: 'yes' | 'no') {
  memory = value;
  try { localStorage.setItem(CONSENT_KEY, value); } catch {}
  if (value === 'yes') return;
  // Remove the cookies Analytics already created.
  const parts = location.hostname.split('.');
  const domains = ['', ...parts.map((_, i) => `; domain=.${parts.slice(i).join('.')}`)];
  for (const name of document.cookie.split(';').map(c => c.split('=')[0].trim()).filter(n => n === '_ga' || n.startsWith('_ga_')))
    for (const domain of domains) document.cookie = `${name}=; Max-Age=0; path=/${domain}`;
}

export function setupAnalytics(path: string) {
  if (!GA_ID || typeof window === 'undefined') return false;
  const w = window as unknown as GtagWindow;
  // Google's opt-out switch: also stops the automatic page views after the script has loaded.
  const off = isStaffPath(path) || getConsent() !== 'yes';
  w[`ga-disable-${GA_ID}`] = off;
  if (off) return false;
  if (!w.gtag) {
    w.dataLayer = w.dataLayer || [];
    // gtag.js only understands the arguments object, not an array.
    w.gtag = function () { w.dataLayer!.push(arguments); };
    w.gtag('js', new Date());
    w.gtag('config', GA_ID, { allow_google_signals: false });
    const script = document.createElement('script');
    script.async = true;
    script.src = `https://www.googletagmanager.com/gtag/js?id=${encodeURIComponent(GA_ID)}`;
    document.head.appendChild(script);
  }
  return true;
}

export function track(event: string, params: Record<string, unknown> = {}) {
  if (typeof window === 'undefined' || !setupAnalytics(window.location.pathname)) return;
  (window as unknown as GtagWindow).gtag!('event', event, params);
}
