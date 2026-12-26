'use client';
import { useEffect, useState } from 'react';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { analyticsEnabled, getConsent, isStaffPath, OPEN_CONSENT, setConsent, setupAnalytics } from '@/lib/analytics';

export function Analytics() {
  const path = usePathname();
  const [asking, setAsking] = useState(false);
  // During render on purpose: the opt-out must be set before the router changes the address.
  setupAnalytics(path);
  useEffect(() => { setupAnalytics(path); }, [path]);
  useEffect(() => {
    if (!analyticsEnabled) return;
    setAsking(!getConsent());
    const open = () => setAsking(true);
    window.addEventListener(OPEN_CONSENT, open);
    return () => window.removeEventListener(OPEN_CONSENT, open);
  }, []);
  function choose(value: 'yes' | 'no') { setConsent(value); setupAnalytics(path); setAsking(false); }
  if (!asking || isStaffPath(path)) return null;
  return <aside className="consent" aria-label="Aviso de cookies">
    <p>Usamos cookies necesarias para que Foodies funcione. Con tu permiso, también Google Analytics para mejorar el sitio. <Link href="/privacidad">Aviso de privacidad</Link></p>
    <div><button className="button secondary compact" onClick={() => choose('no')}>Rechazar</button><button className="button compact" onClick={() => choose('yes')}>Aceptar</button></div>
  </aside>;
}

export function CookiePreferences() {
  if (!analyticsEnabled) return null;
  return <button type="button" className="text-button" onClick={() => window.dispatchEvent(new Event(OPEN_CONSENT))}>Cambiar mi elección de cookies</button>;
}
