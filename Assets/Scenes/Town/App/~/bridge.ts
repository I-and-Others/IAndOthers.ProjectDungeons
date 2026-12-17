import { useEffect, useRef, useState } from "react"
import type { TownState } from "./types"

export function bridge(): any {
    try {
        return CS.ProjectDungeons.UI.TownBridge.Instance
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

export function useTownState(): TownState | null {
    const [state, setState] = useState<TownState | null>(null)
    const handlerRef = useRef<(json: string) => void>(() => {})

    useEffect(() => {
        const parse = (json: string) => {
            try {
                setState(JSON.parse(json))
            } catch {
                // keep last snapshot
            }
        }
        handlerRef.current = parse

        const refresh = () => {
            const b = bridge()
            if (b) parse(b.GetTownStateJson())
            else setState(null)
        }
        refresh()

        const poll = setInterval(refresh, 400)
        const b = bridge()
        if (b) b.add_OnStateChanged(handlerRef.current)

        return () => {
            clearInterval(poll)
            const bb = bridge()
            if (bb) bb.remove_OnStateChanged(handlerRef.current)
        }
    }, [])

    return state
}
