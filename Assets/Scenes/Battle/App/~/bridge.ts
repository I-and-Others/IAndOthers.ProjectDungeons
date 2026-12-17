import { useEffect, useRef, useState } from "react"
import type { BattleState, FloatingEntry, HoveredHex } from "./types"

export function bridge(): any {
    try {
        return CS.ProjectDungeons.UI.UIBridge.Instance
    } catch {
        return null
    }
}

const SPRITE_CACHE: Record<string, any> = {}

export function icon(key: string): any {
    if (!key) return null
    if (SPRITE_CACHE[key]) return SPRITE_CACHE[key]
    const b = bridge()
    if (!b) return null
    const sprite = b.GetIcon(key)
    if (sprite) SPRITE_CACHE[key] = sprite
    return sprite || null
}

export function useBattleState(): BattleState | null {
    const [state, setState] = useState<BattleState | null>(null)
    const handlerRef = useRef<(json: string) => void>(() => {})

    useEffect(() => {
        const parse = (json: string) => {
            try {
                setState(JSON.parse(json))
            } catch {
                // keep last good snapshot
            }
        }
        handlerRef.current = parse

        const refresh = () => {
            const b = bridge()
            if (b) parse(b.GetBattleStateJson())
            else setState(null)
        }
        refresh()
        const earlyRefresh = setTimeout(refresh, 200)
        const poll = setInterval(refresh, 250)
        const b = bridge()
        if (b) b.add_OnStateChanged(handlerRef.current)

        return () => {
            clearTimeout(earlyRefresh)
            clearInterval(poll)
            const bb = bridge()
            if (bb) bb.remove_OnStateChanged(handlerRef.current)
        }
    }, [])

    return state
}

export function useHoveredHex(): HoveredHex | null {
    const [hex, setHex] = useState<HoveredHex | null>(null)

    useEffect(() => {
        const poll = setInterval(() => {
            const b = bridge()
            if (!b) return
            try {
                const parsed: HoveredHex = JSON.parse(b.GetHoveredHexJson())
                setHex(parsed.valid ? parsed : null)
            } catch {
                // ignore
            }
        }, 120)
        return () => clearInterval(poll)
    }, [])

    return hex
}

export function useFloatingTexts(): FloatingEntry[] {
    const [items, setItems] = useState<FloatingEntry[]>([])
    const handlerRef = useRef<(json: string) => void>(() => {})

    useEffect(() => {
        const append = (json: string) => {
            try {
                const payload = JSON.parse(json) as { items: FloatingEntry[] }
                if (!payload.items || payload.items.length === 0) return
                const now = Date.now()
                const tagged = payload.items.map((x) => ({ ...x, bornAt: now }))
                setItems((prev) => [...prev.slice(-14), ...tagged])
            } catch {
                // ignore
            }
        }
        handlerRef.current = append

        const b = bridge()
        if (b) b.add_OnFloatingText(handlerRef.current)

        const reaper = setInterval(() => {
            const cutoff = Date.now() - 1350
            setItems((prev) => prev.filter((item) => (item.bornAt ?? 0) > cutoff))
        }, 150)

        return () => {
            clearInterval(reaper)
            const bb = bridge()
            if (bb) bb.remove_OnFloatingText(handlerRef.current)
        }
    }, [])

    return items
}
