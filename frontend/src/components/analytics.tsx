'use client';
import { useEffect } from 'react';
import { usePathname } from 'next/navigation';
import { setupAnalytics } from '@/lib/analytics';

export function Analytics() {
  const path = usePathname();
  // During render on purpose: the opt-out must be set before the router changes the address.
  setupAnalytics(path);
  useEffect(() => { setupAnalytics(path); }, [path]);
  return null;
}
