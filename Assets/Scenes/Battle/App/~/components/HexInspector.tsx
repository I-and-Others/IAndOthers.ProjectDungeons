import { View, Text, ScrollView } from "onejs-react"
import type { HoveredHex } from "../types"

export function HexInspector({ hex }: { hex: HoveredHex | null }) {
    if (!hex || !hex.valid) return null

    return (
        <View className="w-60 bg-slate-950/92 border border-amber-500/40 rounded-xl p-2.5 mb-2">
            <View className="flex-row items-center justify-between mb-1">
                <Text className="text-xs font-bold text-amber-300" text={`${hex.terrain} (${hex.q}, ${hex.r})`} />
                <Text className="text-xs font-bold text-slate-300" text={hex.elevation > 0 ? `Elev +${hex.elevation}` : hex.elevation < 0 ? "Water" : "Ground"} />
            </View>

            {hex.occupantName && (
                <Text
                    className={`text-xs font-bold mb-0.5 ${hex.isEnemy ? "text-red-300" : "text-sky-300"}`}
                    text={`Unit: ${hex.occupantName}`}
                />
            )}

            {hex.barrelType && (
                <Text className="text-xs font-bold text-orange-300 mb-0.5" text={`Object: ${hex.barrelType}`} />
            )}

            {(hex.surface || hex.cloud) && (
                <Text
                    className="text-xs text-cyan-200 mb-0.5"
                    text={`Tile: ${[hex.surface, hex.cloud].filter(Boolean).join(" + ")}`}
                />
            )}

            {hex.highGroundHint && (
                <View className="bg-amber-950/90 border border-amber-400/70 rounded px-2 py-0.5 mt-1">
                    <Text className="text-xs font-bold text-amber-200" text={hex.highGroundHint} />
                </View>
            )}

            {hex.comboHint && (
                <View className="bg-orange-950/90 border border-orange-400/80 rounded px-2 py-0.5 mt-1">
                    <Text className="text-xs font-bold text-orange-200" text={hex.comboHint} />
                </View>
            )}
        </View>
    )
}

export function CombatLogPanel({ entries }: { entries: string[] }) {
    if (!entries || entries.length === 0) return null
    return (
        <View className="w-60 bg-slate-950/90 border border-slate-700/80 rounded-xl p-2.5">
            <Text className="text-xs font-bold text-amber-300 mb-1" text="COMBAT LOG" />
            <ScrollView className="max-h-32">
                {entries.slice(0, 8).map((line, i) => (
                    <Text key={i} className={`text-xs mb-0.5 ${i === 0 ? "text-slate-100" : "text-slate-400"}`} text={line} />
                ))}
            </ScrollView>
        </View>
    )
}
