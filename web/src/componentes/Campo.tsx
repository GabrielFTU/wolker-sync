import { useId, type InputHTMLAttributes, type ReactNode } from 'react'

type Props = InputHTMLAttributes<HTMLInputElement> & { rotulo: string; ajuda?: ReactNode; erro?: string }

export function Campo({ rotulo, ajuda, erro, ...input }: Props) {
  const id = useId()
  const idAjuda = ajuda ? `${id}-ajuda` : undefined
  const idErro = erro ? `${id}-erro` : undefined
  return (
    <div className="campo">
      <label htmlFor={id}>{rotulo}</label>
      <input
        id={id}
        aria-invalid={erro ? true : undefined}
        aria-describedby={[idAjuda, idErro].filter(Boolean).join(' ') || undefined}
        {...input}
      />
      {ajuda && (
        <p id={idAjuda} className="campo-ajuda">
          {ajuda}
        </p>
      )}
      {erro && (
        <p id={idErro} className="campo-erro">
          {erro}
        </p>
      )}
    </div>
  )
}
