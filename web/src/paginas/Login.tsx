import { useState, type FormEvent } from 'react'
import { api, mensagemDeErro, type Usuario } from '../api'
import { Campo } from '../componentes/Campo'

type Props = { aviso?: string; aoEntrar: (u: Usuario) => void }

export function Login({ aviso, aoEntrar }: Props) {
  const [email, setEmail] = useState('')
  const [senha, setSenha] = useState('')
  const [erro, setErro] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)

  async function entrar(e: FormEvent) {
    e.preventDefault()
    setErro(null)
    setEnviando(true)
    try {
      aoEntrar(await api<Usuario>('/auth/login', { metodo: 'POST', corpo: { email, senha } }))
    } catch (err) {
      setErro(mensagemDeErro(err))
      setSenha('')
    } finally {
      setEnviando(false)
    }
  }

  return (
    <main className="login">
      <form className="cartao login-cartao" onSubmit={entrar} aria-busy={enviando}>
        <div className="marca marca-grande">
          <img src="/favicon.svg" alt="" width={36} height={36} />
          <span>Elite Financeiro</span>
        </div>
        <h1>Entrar</h1>
        {aviso && !erro && (
          <p className="aviso" role="status">
            {aviso}
          </p>
        )}
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <Campo
          rotulo="E-mail"
          type="email"
          name="email"
          autoComplete="username"
          required
          autoFocus
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />
        <Campo
          rotulo="Senha"
          type="password"
          name="senha"
          autoComplete="current-password"
          required
          value={senha}
          onChange={(e) => setSenha(e.target.value)}
        />
        <button type="submit" className="botao botao-primario botao-largo" disabled={enviando}>
          {enviando ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
    </main>
  )
}
