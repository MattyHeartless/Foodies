import type { Metadata } from 'next';
import { CookiePreferences } from '@/components/analytics';

export const metadata: Metadata = { title: 'Aviso de privacidad · Foodies' };
// Public contact for privacy requests.
const CONTACT_EMAIL = 'lucho.rules23@gmail.com';

export default function Privacy() {
  return <main className="page narrow"><span className="eyebrow">TUS DATOS</span><h1>Aviso de privacidad<span className="orange">.</span></h1><p className="intro">Última actualización: 26 de diciembre de 2026.</p>
    <section className="form-card privacy">
      <h2>Responsable</h2>
      <p>Jair Mancilla Molina (Foodies), con domicilio en Nebulosa 2913, Guadalajara, Jalisco, México, es responsable del tratamiento de tus datos personales. Contacto: {CONTACT_EMAIL}.</p>
      <h2>Qué datos recabamos</h2>
      <ul>
        <li>Nombre y correo de tu cuenta de Google, al iniciar sesión.</li>
        <li>Tu número de celular.</li>
        <li>Tus pedidos: tienda, platillos, notas, importes, horarios y estado.</li>
        <li>Si lo aceptas, datos de navegación mediante Google Analytics.</li>
      </ul>
      <p>No pedimos datos de tarjetas: pagas directamente en la tienda. No incluyas datos personales sensibles en las notas de tus platillos.</p>
      <h2>Para qué los usamos</h2>
      <p>Para identificarte, verificar tu teléfono, recibir y preparar tus pedidos, avisarte por SMS y atender tus dudas. De forma secundaria, y solo si lo aceptas, para medir el uso del sitio y mejorarlo. No vendemos tus datos ni los usamos para enviarte publicidad.</p>
      <h2>Con quién se comparten</h2>
      <ul>
        <li>La tienda donde pides recibe los platillos, notas e importes de tu pedido.</li>
        <li>Altiria recibe tu número y el texto del mensaje para enviarte los SMS.</li>
        <li>Google, para el inicio de sesión y, si lo aceptas, para Analytics.</li>
        <li>El proveedor de alojamiento del sitio.</li>
      </ul>
      <p>Algunos de estos proveedores pueden tratar datos fuera de México. También podemos entregarlos cuando una autoridad competente lo exija conforme a la ley.</p>
      <h2>Tus derechos</h2>
      <p>Puedes pedir el acceso, rectificación o cancelación de tus datos, oponerte a su uso o revocar tu consentimiento. Escribe a {CONTACT_EMAIL} desde el correo de tu cuenta, indicando tu nombre y qué solicitas. Responderemos en un máximo de 20 días hábiles. Conservamos tus datos mientras tu cuenta esté activa o sean necesarios para cumplir obligaciones legales.</p>
      <h2>Cookies</h2>
      <p>Usamos cookies y almacenamiento del navegador necesarios para mantener tu sesión, proteger tus solicitudes y guardar tu carrito. Las cookies de Google Analytics son opcionales y solo se activan si las aceptas.</p>
      <CookiePreferences/>
      <h2>Cambios a este aviso</h2>
      <p>Publicaremos cualquier cambio en esta página.</p>
    </section>
  </main>;
}
