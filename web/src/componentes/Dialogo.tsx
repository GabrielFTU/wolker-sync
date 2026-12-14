import { useEffect, useId, useRef, type ReactNode } from 'react'

type Props = { aberto: boolean; titulo: string; aoFechar: () => void; bloqueado?: boolean; largo?: boolean; children: ReactNode }

export function Dialogo({ aberto, titulo, aoFechar, bloqueado, largo, children }: Props) {
  const ref = useRef<HTMLDialogElement>(null)
  const idTitulo = useId()

  useEffect(() => {
    const d = ref.current
    if (!d) return
    if (aberto && !d.open) d.showModal()
    if (!aberto && d.open) d.close()
  }, [aberto])

  return (
    <dialog
      ref={ref}
      className={largo ? 'dialogo dialogo-largo' : 'dialogo'}
      aria-labelledby={idTitulo}
      onCancel={(e) => {
        e.preventDefault()
        if (!bloqueado) aoFechar()
      }}
    >
      <div className="dialogo-cabecalho">
        <h2 id={idTitulo}>{titulo}</h2>
        <button
          type="button"
          className="botao-icone"
          aria-label="Fechar"
          disabled={bloqueado}
          onClick={aoFechar}
        >
          <span aria-hidden="true">×</span>
        </button>
      </div>
      {aberto && children}
    </dialog>
  )
}
