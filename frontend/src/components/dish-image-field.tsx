'use client';
import { useEffect, useRef, useState } from 'react';
import { Upload } from 'lucide-react';
import { api } from '@/lib/api';
import styles from './store-cover-field.module.css';

export function DishImageField({ value, onChange, storeId, onUploadingChange }: { value: string; onChange: (value: string) => void; storeId: string; onUploadingChange: (uploading: boolean) => void }) {
  const input = useRef<HTMLInputElement>(null);
  const controller = useRef<AbortController | null>(null);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState('');
  const [failed, setFailed] = useState('');
  const managed = value.startsWith('/api/v1/media/stores/');
  useEffect(() => () => { controller.current?.abort(); onUploadingChange(false); }, []);
  async function upload(file?: File) {
    if (!file || uploading) return;
    setError('');
    if (file.size > 5 * 1024 * 1024) { setError('La imagen debe pesar como máximo 5 MB.'); return; }
    if (!['image/jpeg','image/png','image/webp'].includes(file.type)) { setError('Selecciona una imagen JPG, PNG o WebP.'); return; }
    setUploading(true); onUploadingChange(true);
    const current = controller.current = new AbortController();
    const body = new FormData(); body.append('file',file);
    try {
      const response = await api<{url:string}>(`/admin/stores/${storeId}/dish-image`, {method:'POST',body,signal:current.signal});
      if (!current.signal.aborted) onChange(response.url);
    } catch (failure) { if (!current.signal.aborted) setError((failure as Error).message); }
    finally { if (!current.signal.aborted) { setUploading(false); onUploadingChange(false); } }
  }
  return <div className={styles.field}>
    <label>Foto del platillo (opcional)</label>
    <input ref={input} className={styles.fileInput} type="file" accept="image/jpeg,image/png,image/webp" disabled={uploading} aria-label="Seleccionar foto del platillo" onChange={event => { const file=event.target.files?.[0];event.target.value='';void upload(file); }}/>
    <button type="button" className="button secondary" disabled={uploading} onClick={()=>input.current?.click()}><Upload size={17}/>{uploading?'Subiendo imagen…':managed?'Cambiar imagen':'Subir imagen'}</button>
    <p className={styles.uploadHelp}>JPG, PNG o WebP, hasta 5 MB.</p>
    <label htmlFor="dish-image-url">O usa una URL HTTPS
      <input id="dish-image-url" type="url" pattern="https://.*" maxLength={500} disabled={uploading} value={managed ? '' : value} onChange={event => {setError('');onChange(event.target.value);}} placeholder="https://…"/>
    </label>
    {error&&<p className={styles.error} role="alert">{error}</p>}
    {value && (failed === value ? <p role="status">No se pudo cargar la vista previa.</p> : <div className={styles.preview}><img src={value} alt="Vista previa de la foto del platillo" referrerPolicy="no-referrer" onError={()=>setFailed(value)}/></div>)}
    {managed&&<p role="status" className={styles.uploadHelp}>Imagen subida. Se publica al guardar el platillo.</p>}
    {value && <button type="button" className="text-button" disabled={uploading} onClick={() => onChange('')}>Quitar foto</button>}
  </div>;
}
