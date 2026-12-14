import { useState, type FormEvent } from 'react'
import { api, mensagemDeErro } from '../api'
import { Campo } from '../componentes/Campo'

const MINIMO = 10

export function MinhaSenha() {
  const [atual, setAtual] = useState('')
  const [nova, setNova] = useState('')
  const [confirmacao, setConfirmacao] = useState('')
  const [erro, setErro] = useState<string | null>(null)
  const [sucesso, setSucesso] = useState(false)
  const [enviando, setEnviando] = useState(false)
  const [tentou, setTentou] = useState(false)

  const erroNova = tentou && nova.length < MINIMO ? `Use pelo menos ${MINIMO} caracteres.` : undefined
  const erroConfirmacao = tentou && confirmacao !== nova ? 'As senhas não são iguais.' : undefined

  async function salvar(e: FormEvent) {
    e.preventDefault()
    setTentou(true)
    setSucesso(false)
    setErro(null)
    if (nova.length < MINIMO || confirmacao !== nova) return
    setEnviando(true)
    try {
      await api('/auth/senha', { metodo: 'POST', corpo: { senhaAtual: atual, novaSenha: nova } })
      setSucesso(true)
      setAtual('')
      setNova('')
      setConfirmacao('')
      setTentou(false)
    } catch (err) {
      setErro(mensagemDeErro(err))
    } finally {
      setEnviando(false)
    }
  }

  return (
    <section className="pagina pagina-estreita">
      <h1>Minha senha</h1>
      <form className="cartao" onSubmit={salvar} noValidate aria-busy={enviando}>
        <div aria-live="polite">
          {sucesso && <p className="sucesso">Senha alterada.</p>}
        </div>
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <Campo
          rotulo="Senha atual"
          type="password"
          autoComplete="current-password"
          required
          value={atual}
          onChange={(e) => setAtual(e.target.value)}
        />
        <Campo
          rotulo="Nova senha"
          type="password"
          autoComplete="new-password"
          required
          minLength={MINIMO}
          ajuda={`Pelo menos ${MINIMO} caracteres.`}
          erro={erroNova}
          value={nova}
          onChange={(e) => setNova(e.target.value)}
        />
        <Campo
          rotulo="Repita a nova senha"
          type="password"
          autoComplete="new-password"
          required
          erro={erroConfirmacao}
          value={confirmacao}
          onChange={(e) => setConfirmacao(e.target.value)}
        />
        <button type="submit" className="botao botao-primario" disabled={enviando}>
          {enviando ? 'Salvando…' : 'Alterar senha'}
        </button>
      </form>
    </section>
  )
}
