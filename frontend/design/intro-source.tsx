import { useEffect, useRef, useState } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource-variable/geologica'
import './style.css'
import { playFilm } from './scene'

const menu = ['Мои проекты', 'Маркетплейс', 'Войти']
const create = 'Создать планировку'
const inside = 'Зайти внутрь'
const storageKey = 'homevision.home.description'
function readDraft() {
  try { return localStorage.getItem(storageKey) || '' } catch { return '' }
}

function App() {
  const [portrait] = useState(()=>matchMedia('(orientation: portrait)').matches)
  const poster = portrait ? '/dusk.jpg' : '/drive.jpg'
  const video = useRef<HTMLVideoElement>(null)
  const canvas = useRef<HTMLCanvasElement>(null)
  const dialog = useRef<HTMLDialogElement>(null)
  const [done, setDone] = useState(matchMedia('(prefers-reduced-motion: reduce)').matches)
  const [showVideo, setShowVideo] = useState(!done)
  const [panel, setPanel] = useState('')
  const [draft, setDraft] = useState(readDraft)
  const [message, setMessage] = useState('')
  const [expanded, setExpanded] = useState(false)

  useEffect(() => {
    if (!done && video.current) return playFilm(video.current, canvas.current, () => setDone(true))
    const timer = setTimeout(() => setShowVideo(false), 450)
    return () => clearTimeout(timer)
  }, [done])

  function open(title: string) {
    setPanel(title)
    setMessage('')
    setExpanded(false)
    dialog.current?.showModal()
  }

  function save() {
    try {
      localStorage.setItem(storageKey, draft.trim())
      setMessage('Черновик сохранён в этом браузере.')
    } catch { setMessage('Браузер не разрешил сохранить текст. Скопируйте его перед выходом.') }
  }

  return <main className={(done ? "complete" : "playing") + (portrait ? " vertical" : " wide")} onKeyDown={e => { if (e.key === 'Escape') setExpanded(false) }}>
    <div className="scene" aria-hidden="true">
      {portrait && (done ? <img className="backdrop" src={poster} alt="" /> : <canvas className="backdrop" ref={canvas} width="64" height="114" />)}
      <img className="film" src={poster} alt="" />
      {showVideo &&
        <video ref={video} className="film" src={portrait ? '/assembly.mp4' : '/drive.mp4'} muted playsInline preload="auto"
          onEnded={()=>setDone(true)} onError={()=>setDone(true)} />}
    </div>
    <header hidden={!done}>
      <a className="brand" href="./" aria-label="HomeVision AI — главная">
        <svg viewBox="0 0 44 36" fill="none" stroke="currentColor" strokeWidth="3.4"><path d="M2 34V17L22 2l20 15v17Z"/></svg>
        HomeVision AI
      </a>
      <button className="toggle" aria-label="Меню" aria-expanded={expanded} onClick={()=>setExpanded(!expanded)}>{expanded?'✕':'☰'}</button>
      <nav className={expanded?'expanded':''}>
        {menu.map(label=><button key={label} onClick={()=>open(label)}>{label}</button>)}
      </nav>
    </header>
    <section hidden={!done} onClick={()=>setExpanded(false)}>
      <h1>Ваш будущий<br/>дом начинается<br/>здесь.</h1>
      <div className="actions">
        <button className="primary" onClick={()=>open(create)}>{create} <span aria-hidden="true">↗</span></button>
        {done && <button className="inside" onClick={()=>open(inside)}>{inside} →</button>}
      </div>
    </section>
    {!done && <button className="skip" onClick={()=>{setShowVideo(false);setDone(true)}}>Пропустить <span>→</span></button>}
    <dialog ref={dialog} aria-labelledby="title" onClick={e=>{if(e.target===dialog.current) dialog.current.close()}}>
      <article>
        <button className="close" aria-label="Закрыть" onClick={()=>dialog.current?.close()}>×</button>
        <h2 id="title">{panel}</h2>
        {panel===create ? <>
          <label htmlFor="brief">Опишите квартиру или дом</label>
          <textarea id="brief" value={draft} onChange={e=>{setDraft(e.target.value);setMessage('')}} placeholder="Например, двухэтажный дом с тремя спальнями и террасой" />
          <p>Пока можно сохранить описание на этом устройстве. Генерация планировок появится позже.</p>
          <button className="primary" disabled={!draft.trim()} onClick={save}>Сохранить черновик</button>
          <div role="status">{message}</div>
        </> : <p>{panel===inside?'Прогулка по дому появится в следующей версии.':'Раздел пока в разработке.'}</p>}
      </article>
    </dialog>
  </main>
}
createRoot(document.getElementById('root')!).render(<App />)
