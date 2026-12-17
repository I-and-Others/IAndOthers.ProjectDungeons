import { View, Text, Button } from "onejs-react"
import { bridge } from "../bridge"
import type { BattleState, FloatingEntry } from "../types"

function floatingStyle(kind: string): string {
    switch (kind) {
        case "crit":
            return "text-amber-300 text-lg font-bold bg-slate-950/85 border border-amber-400 px-2 py-0.5 rounded"
        case "combo":
            return "text-orange-200 text-base font-bold bg-orange-950/90 border border-orange-400 px-2 py-0.5 rounded"
        case "heal":
            return "text-emerald-300 text-base font-bold bg-emerald-950/85 border border-emerald-400 px-2 py-0.5 rounded"
        case "status":
            return "text-purple-200 text-xs font-bold bg-purple-950/85 border border-purple-400 px-2 py-0.5 rounded"
        default:
            return "text-red-300 text-base font-bold bg-slate-950/80 border border-red-500/60 px-2 py-0.5 rounded"
    }
}

export function FloatingTextOverlay({ items }: { items: FloatingEntry[] }) {
    if (!items || items.length === 0) return null
    return (
        <View className="absolute inset-0" pickingMode="Ignore">
            {items.map((item) => (
                <View
                    key={item.id}
                    className={`absolute ${floatingStyle(item.kind)}`}
                    style={{ left: `${item.xPct}%`, top: `${item.yPct}%` }}
                    pickingMode="Ignore"
                >
                    <Text text={item.text} />
                </View>
            ))}
        </View>
    )
}

export function GameOverModal({ state }: { state: BattleState }) {
    if (state.phase !== "gameover") return null
    const victory = state.message.toLowerCase().includes("victory")

    return (
        <View className="absolute inset-0 bg-slate-950/80 items-center justify-center">
            <View className={`w-96 rounded-2xl border-2 p-6 items-center ${victory ? "bg-slate-900 border-amber-400" : "bg-stone-950 border-red-600"}`}>
                <Text
                    className={`text-2xl font-bold mb-2 ${victory ? "text-amber-300" : "text-red-400"}`}
                    text={victory ? "VICTORY" : "DEFEAT"}
                />
                <Text className="text-sm text-slate-200 mb-3 text-center" text={state.message} />
                <Text
                    className="text-xs text-slate-400 mb-4"
                    text={`Returning to Town in ${Math.max(0, Math.ceil(state.countdown))}s...`}
                />
                <Button
                    className="bg-amber-600 border-2 border-amber-300 rounded-xl px-5 py-2.5"
                    onClick={() => bridge()?.ReturnToTown()}
                >
                    <Text className="text-sm font-bold text-slate-950" text="Return to Town Now" />
                </Button>
            </View>
        </View>
    )
}
