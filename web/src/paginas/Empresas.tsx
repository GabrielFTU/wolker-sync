import { useCallback, useEffect, useState } from 'react'
import { api, mensagemDeErro, type Empresa, type Sincronizacao } from '../api'
import { Dialogo } from '../componentes/Dialogo'
import { formatarDataHora } from '../formatos'
import { FormEmpresa } from './FormEmpresa'

type Carga = { estado: 'carregando' } | { estado: 'erro'; mensagem: string } | { estado: 'pronto'; empresas: Empresa[] }
type Edicao = { modo: 'nova' } | { modo: 'editar'; empresa: Empresa } | null

const ATUALIZAR_A_CADA_MS = 30_000

export function Empresas() {
  const [carga, setCarga] = useState<Carga>({ estado: 'carregando' })
  const [edicao, setEdicao] = useState<Edicao>(null)
  const [desativando, setDesativando] = useState<Empresa | null>(null)
  const [ocupada, setOcupada] = useState<number | null>(null)
  const [errosCartao, setErrosCartao] = useState<Record<number, string>>({})
  const [anuncio, setAnuncio] = useState('')

  const carregar = useCallback(async (sinal?: AbortSignal) => {
    try {
      const empresas = await api<Empresa[]>('/empresas', { sinal })
      setCarga({ estado: 'pronto', empresas })
    } catch (e) {
      if (e instanceof DOMException) return
      setCarga((atual) => (atual.estado === 'pronto' ? atual : { estado: 'erro', mensagem: mensagemDeErro(e) }))
    }
  }, [])

  useEffect(() => {
    const controle = new AbortController()
    void carregar(controle.signal)
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') void carregar(controle.signal)
    }, ATUALIZAR_A_CADA_MS)
    return () => {
      controle.abort()
      window.clearInterval(timer)
    }
  }, [carregar])

  function substituir(empresa: Empresa) {
    setCarga((atual) => {
      if (atual.estado !== 'pronto') return { estado: 'pronto', empresas: [empresa] }
      const existe = atual.empresas.some((e) => e.id === empresa.id)
      const empresas = existe
        ? atual.empresas.map((e) => (e.id === empresa.id ? empresa : e))
        : [...atual.empresas, empresa].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'))
      return { estado: 'pronto', empresas }
    })
  }

  async function acaoNoCartao(empresa: Empresa, acao: () => Promise<Empresa>, sucesso: (e: Empresa) => string) {
    setOcupada(empresa.id)
    setErrosCartao(({ [empresa.id]: _, ...resto }) => resto)
    try {
      const atualizada = await acao()
      substituir(atualizada)
      setAnuncio(sucesso(atualizada))
    } catch (e) {
      setErrosCartao((atual) => ({ ...atual, [empresa.id]: mensagemDeErro(e) }))
    } finally {
      setOcupada(null)
    }
  }

  const testar = (empresa: Empresa) =>
    acaoNoCartao(
      empresa,
      () => api<Empresa>(`/empresas/${empresa.id}/testar`, { metodo: 'POST' }),
      (e) => `${e.nome}: ${e.ultimoTesteMensagem ?? 'teste concluído'}`,
    )

  const definirAtivo = (empresa: Empresa, ativo: boolean) =>
    acaoNoCartao(
      empresa,
      () => api<Empresa>(`/empresas/${empresa.id}/ativo`, { metodo: 'POST', corpo: { ativo } }),
      (e) => `${e.nome} ${ativo ? 'ativada' : 'desativada'}.`,
    )

  return (
    <section className="pagina">
      <div className="pagina-cabecalho">
        <div>
          <h1>Empresas</h1>
          <p className="subtitulo">
            Um token da Nexus por CNPJ. O token fica criptografado no banco e nunca é mostrado de novo.
          </p>
        </div>
        <button type="button" className="botao botao-primario" onClick={() => setEdicao({ modo: 'nova' })}>
          Adicionar empresa
        </button>
      </div>

      <p className="anuncio" aria-live="polite" role="status">
        {anuncio}
      </p>

      {carga.estado === 'carregando' && (
        <p className="cartao" role="status" aria-busy="true">
          Carregando empresas…
        </p>
      )}

      {carga.estado === 'erro' && (
        <div className="cartao" role="alert">
          <p className="erro">Não foi possível carregar as empresas: {carga.mensagem}</p>
          <button type="button" className="botao botao-secundario" onClick={() => void carregar()}>
            Tentar de novo
          </button>
        </div>
      )}

      {carga.estado === 'pronto' && carga.empresas.length === 0 && (
        <div className="cartao vazio">
          <p>
            <strong>Nenhuma empresa cadastrada.</strong>
          </p>
          <p>Adicione cada CNPJ com o token que a Nexus forneceu. A sincronização começa sozinha em até 1 minuto.</p>
        </div>
      )}

      {carga.estado === 'pronto' && carga.empresas.length > 0 && (
        <ul className="lista-empresas">
          {carga.empresas.map((empresa) => (
            <li key={empresa.id} className={`cartao empresa${empresa.ativo ? '' : ' empresa-inativa'}`}>
              <div className="empresa-topo">
                <div className="empresa-titulo">
                  <h2>{empresa.nome}</h2>
                  <span className="cnpj">{empresa.cnpjFormatado}</span>
                </div>
                <span className={`selo ${empresa.ativo ? 'selo-ok' : 'selo-neutro'}`}>
                  {empresa.ativo ? 'Ativa' : 'Inativa'}
                </span>
              </div>

              <dl className="empresa-dados">
                <div>
                  <dt>Token</dt>
                  <dd>
                    {empresa.tokenFinal ? (
                      <>
                        <code>{empresa.tokenFinal}</code>
                        <span className="discreto"> · trocado em {formatarDataHora(empresa.tokenAtualizadoEm)}</span>
                      </>
                    ) : (
                      'Sem token'
                    )}
                  </dd>
                </div>
                <div>
                  <dt>Último teste</dt>
                  <dd>
                    <ResultadoTeste empresa={empresa} />
                  </dd>
                </div>
                <div>
                  <dt>Sincronização</dt>
                  <dd>
                    <ResumoSync sync={empresa.ultimaSincronizacao} ativa={empresa.ativo} />
                  </dd>
                </div>
                {empresa.cargaInicial.mesesTotal > 0 && (
                  <div>
                    <dt>Carga inicial</dt>
                    <dd>
                      {empresa.cargaInicial.mesesOk} de {empresa.cargaInicial.mesesTotal} meses carregados
                      {empresa.cargaInicial.mesesErro > 0 && (
                        <span className="texto-erro"> · {empresa.cargaInicial.mesesErro} com erro</span>
                      )}
                    </dd>
                  </div>
                )}
              </dl>

              {errosCartao[empresa.id] && (
                <p className="erro" role="alert">
                  {errosCartao[empresa.id]}
                </p>
              )}

              <div className="empresa-acoes">
                <button
                  type="button"
                  className="botao botao-secundario"
                  onClick={() => setEdicao({ modo: 'editar', empresa })}
                  aria-label={`Trocar token / nome de ${empresa.nome}`}
                >
                  Trocar token / nome
                </button>
                <button
                  type="button"
                  className="botao botao-secundario"
                  disabled={ocupada === empresa.id || !empresa.tokenFinal}
                  onClick={() => void testar(empresa)}
                  aria-label={`Testar conexão de ${empresa.nome}`}
                >
                  {ocupada === empresa.id ? 'Aguarde…' : 'Testar conexão'}
                </button>
                <button
                  type="button"
                  className="botao botao-fantasma"
                  disabled={ocupada === empresa.id}
                  onClick={() => (empresa.ativo ? setDesativando(empresa) : void definirAtivo(empresa, true))}
                  aria-label={`${empresa.ativo ? 'Desativar' : 'Ativar'} ${empresa.nome}`}
                >
                  {empresa.ativo ? 'Desativar' : 'Ativar'}
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}

      <Dialogo
        aberto={edicao !== null}
        titulo={edicao?.modo === 'editar' ? `Editar ${edicao.empresa.nome}` : 'Adicionar empresa'}
        aoFechar={() => setEdicao(null)}
      >
        {edicao && (
          <FormEmpresa
            empresa={edicao.modo === 'editar' ? edicao.empresa : null}
            aoCancelar={() => setEdicao(null)}
            aoSalvar={(empresa) => {
              substituir(empresa)
              setEdicao(null)
              setAnuncio(`${empresa.nome} salva. ${empresa.ultimoTesteMensagem ?? ''}`)
            }}
          />
        )}
      </Dialogo>

      <Dialogo aberto={desativando !== null} titulo="Desativar empresa?" aoFechar={() => setDesativando(null)}>
        {desativando && (
          <div className="dialogo-corpo">
            <p>
              A sincronização de <strong>{desativando.nome}</strong> vai parar. Os dados já carregados continuam no
              banco e você pode reativar quando quiser.
            </p>
            <div className="dialogo-acoes">
              <button type="button" className="botao botao-secundario" onClick={() => setDesativando(null)}>
                Cancelar
              </button>
              <button
                type="button"
                className="botao botao-perigo"
                onClick={() => {
                  const alvo = desativando
                  setDesativando(null)
                  void definirAtivo(alvo, false)
                }}
              >
                Desativar
              </button>
            </div>
          </div>
        )}
      </Dialogo>
    </section>
  )
}

function ResultadoTeste({ empresa }: { empresa: Empresa }) {
  if (empresa.ultimoTesteOk === null || !empresa.ultimoTesteEm) return <span className="discreto">Nunca testado</span>
  return (
    <>
      <span className={empresa.ultimoTesteOk ? 'texto-ok' : 'texto-erro'}>
        {empresa.ultimoTesteOk ? 'OK' : 'Falhou'}
      </span>
      <span className="discreto"> · {formatarDataHora(empresa.ultimoTesteEm)}</span>
      {empresa.ultimoTesteMensagem && <span className="mensagem-teste">{empresa.ultimoTesteMensagem}</span>}
    </>
  )
}

const nomesTipo: Record<Sincronizacao['tipo'], string> = {
  carga_inicial: 'Carga inicial',
  incremental: 'Incremental',
  completa: 'Carga completa',
  teste: 'Modo teste',
}

function ResumoSync({ sync, ativa }: { sync: Sincronizacao | null; ativa: boolean }) {
  if (!sync) return <span className="discreto">{ativa ? 'Aguardando a primeira sincronização' : 'Nunca sincronizada'}</span>
  const tipo = nomesTipo[sync.tipo] ?? sync.tipo
  switch (sync.status) {
    case 'executando':
      return (
        <span>
          <span className="texto-andamento">{tipo} em andamento</span>
          <span className="discreto"> · desde {formatarDataHora(sync.inicio)}</span>
        </span>
      )
    case 'ok':
      return (
        <span>
          <span className="texto-ok">{tipo} concluída</span>
          <span className="discreto"> · {formatarDataHora(sync.fim)}</span>
        </span>
      )
    default:
      return (
        <span>
          <span className="texto-erro">
            {tipo} {sync.status === 'cancelado' ? 'interrompida' : 'com erro'}
          </span>
          <span className="discreto"> · {formatarDataHora(sync.fim ?? sync.inicio)}</span>
          {sync.erro && <span className="mensagem-teste">{sync.erro}</span>}
        </span>
      )
  }
}
