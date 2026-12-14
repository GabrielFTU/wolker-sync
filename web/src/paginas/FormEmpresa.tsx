import { useState, type FormEvent } from 'react'
import { api, mensagemDeErro, type Empresa } from '../api'
import { Campo } from '../componentes/Campo'
import { cnpjValido, mascararCnpj } from '../formatos'

type Props = { empresa: Empresa | null; aoSalvar: (e: Empresa) => void; aoCancelar: () => void }

export function FormEmpresa({ empresa, aoSalvar, aoCancelar }: Props) {
  const nova = empresa === null
  const [cnpj, setCnpj] = useState('')
  const [nome, setNome] = useState(empresa?.nome ?? '')
  const [token, setToken] = useState('')
  const [mostrarToken, setMostrarToken] = useState(false)
  const [tentou, setTentou] = useState(false)
  const [erro, setErro] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)

  const tokenLimpo = token.trim()
  const erros = {
    cnpj: nova && !cnpjValido(cnpj) ? 'CNPJ inválido. Confira os 14 números.' : undefined,
    nome: nome.trim().length === 0 ? 'Informe o nome da empresa.' : undefined,
    token: nova && tokenLimpo.length === 0 ? 'Cole o token da Nexus.' : /\s/.test(tokenLimpo) ? 'O token não pode ter espaços.' : undefined,
  }
  const valido = !erros.cnpj && !erros.nome && !erros.token

  async function salvar(e: FormEvent) {
    e.preventDefault()
    setTentou(true)
    setErro(null)
    if (!valido) return
    setEnviando(true)
    try {
      const salva = nova
        ? await api<Empresa>('/empresas', { metodo: 'POST', corpo: { cnpj, nome: nome.trim(), token: tokenLimpo } })
        : await api<Empresa>(`/empresas/${empresa.id}`, {
            metodo: 'PUT',
            corpo: { nome: nome.trim(), token: tokenLimpo || null },
          })
      setToken('')
      aoSalvar(salva)
    } catch (err) {
      setErro(mensagemDeErro(err))
    } finally {
      setEnviando(false)
    }
  }

  const trocandoToken = nova || tokenLimpo.length > 0

  return (
    <form className="dialogo-corpo" onSubmit={salvar} noValidate aria-busy={enviando}>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {nova ? (
        <Campo
          rotulo="CNPJ"
          inputMode="numeric"
          autoComplete="off"
          placeholder="00.000.000/0000-00"
          required
          autoFocus
          erro={tentou ? erros.cnpj : undefined}
          value={cnpj}
          onChange={(e) => setCnpj(mascararCnpj(e.target.value))}
        />
      ) : (
        <p className="discreto">CNPJ {empresa.cnpjFormatado}</p>
      )}
      <Campo
        rotulo="Nome"
        autoComplete="organization"
        maxLength={120}
        required
        autoFocus={!nova}
        erro={tentou ? erros.nome : undefined}
        value={nome}
        onChange={(e) => setNome(e.target.value)}
      />
      <div className="campo-com-botao">
        <Campo
          rotulo={nova ? 'Token da Nexus' : 'Novo token (opcional)'}
          type={mostrarToken ? 'text' : 'password'}
          autoComplete="off"
          spellCheck={false}
          autoCapitalize="off"
          required={nova}
          ajuda={
            nova
              ? 'Ele é testado na Nexus antes de salvar.'
              : `Deixe em branco para manter o token atual${empresa.tokenFinal ? ` (${empresa.tokenFinal})` : ''}.`
          }
          erro={tentou ? erros.token : undefined}
          value={token}
          onChange={(e) => setToken(e.target.value)}
        />
        <button
          type="button"
          className="botao botao-fantasma botao-pequeno"
          aria-pressed={mostrarToken}
          onClick={() => setMostrarToken((v) => !v)}
        >
          {mostrarToken ? 'Ocultar' : 'Mostrar'}
        </button>
      </div>
      <div className="dialogo-acoes">
        <button type="button" className="botao botao-secundario" onClick={aoCancelar} disabled={enviando}>
          Cancelar
        </button>
        <button type="submit" className="botao botao-primario" disabled={enviando}>
          {enviando ? (trocandoToken ? 'Testando na Nexus…' : 'Salvando…') : trocandoToken ? 'Testar e salvar' : 'Salvar'}
        </button>
      </div>
    </form>
  )
}
