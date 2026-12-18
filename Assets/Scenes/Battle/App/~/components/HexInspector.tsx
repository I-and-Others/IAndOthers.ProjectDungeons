import { View, Text, ScrollView } from "onejs-react"
import type { HoveredHex } from "../types"

export function HexInspector({ hex }: { hex: HoveredHex | null }) {
    if (!hex || !hex.valid) return null

    return (
        <View
            className="rounded-lg p-2 mb-1.5"
            style={{ width: 186, backgroundColor: "rgba(9, 14, 26, 0.88)", borderWidth: 1, borderColor: "rgba(245, 158, 11, 0.45)" }}
        >
            <View className="flex-row items-center justify-between mb-0.5">
                <Text className="font-bold text-amber-300" style={{ fontSize: 10 }} text={`${hex.terrain} (${hex.q},${hex.r})`} />
                <Text className="font-bold text-slate-300" style={{ fontSize: 9 }} text={hex.elevation > 0 ? `E+${hex.elevation}` : hex.elevation < 0 ? "Water" : "E0"} />
            </View>

            {hex.occupantName && (
                <Text
                    className="font-bold"
                    style={{ fontSize: 10, color: hex.isEnemy ? "#fca5a5" : "#7dd3fc" }}
                    text={hex.occupantName}
                />
            )}

            {hex.barrelType && (
                <Text className="font-bold text-orange-300" style={{ fontSize: 9 }} text={hex.barrelType} />
            )}

            {(hex.surface || hex.cloud) && (
                <Text
                    className="text-cyan-200"
                    style={{ fontSize: 9 }}
                    text={[hex.surface, hex.cloud].filter(Boolean).join(" + ")}
                />
            )}

            {hex.highGroundHint && (
                <View className="rounded px-1.5 py-0.5 mt-0.5" style={{ backgroundColor: "rgba(120,53,15,0.9)", borderWidth: 1, borderColor: "#f59e0b" }}>
                    <Text className="font-bold text-amber-200" style={{ fontSize: 9 }} text={hex.highGroundHint} />
                </View>
            )}

            {hex.comboHint && (
                <View className="rounded px-1.5 py-0.5 mt-0.5" style={{ backgroundColor: "rgba(124,45,18,0.92)", borderWidth: 1, borderColor: "#fb923c" }}>
                    <Text className="font-bold text-orange-200" style={{ fontSize: 9 }} text={hex.comboHint} />
                </View>
            )}
        </View>
    )
}

export function CombatLogPanel({ entries }: { entries: string[] }) {
    if (!entries || entries.length === 0) return null
    return (
        <View
            className="rounded-lg p-2"
            style={{ width: 186, backgroundColor: "rgba(9, 14, 26, 0.84)", borderWidth: 1, borderColor: "#334155" }}
        >
            <Text className="font-bold text-amber-300 mb-0.5" style={{ fontSize: 9, letterSpacing: 0.8 }} text="LOG" />
            <ScrollView style={{ maxHeight: 90 }}>
                {entries.slice(0, 6).map((line, i) => (
                    <Text
                        key={i}
                        style={{ fontSize: 9, marginBottom: 1, color: i === 0 ? "#e2e8f0" : "#94a3b8" }}
                        text={line}
                    />
                ))}
            </ScrollView>
        </View>
    )
}
