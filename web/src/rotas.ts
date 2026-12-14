import { useEffect, useState } from 'react'

export type Rota = 'inicio' | 'receber' | 'empresas' | 'senha'

function lerRota(): Rota {
  const h = window.location.hash.replace(/^#\/?/, '')
  if (h === 'receber' || h === 'empresas' || h === 'senha') return h
  return 'inicio'
}

export function useRota(): Rota {
  const [rota, setRota] = useState<Rota>(lerRota)
  useEffect(() => {
    const aoMudar = () => setRota(lerRota())
    window.addEventListener('hashchange', aoMudar)
    return () => window.removeEventListener('hashchange', aoMudar)
  }, [])
  return rota
}

export const link = (rota: Rota) => (rota === 'inicio' ? '#/' : `#/${rota}`)
