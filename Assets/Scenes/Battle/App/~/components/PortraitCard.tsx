import { View, Text, Image } from "onejs-react"
import { icon } from "../bridge"
import type { CharSnap } from "../types"

function Bar({ value, max, fillColor, trackColor }: { value: number; max: number; fillColor: string; trackColor: string }) {
    const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0
    return (
        <View
            className="flex-1 rounded-sm overflow-hidden"
            style={{ height: 6, backgroundColor: trackColor }}
        >
            <View style={{ width: `${pct}%`, height: "100%", backgroundColor: fillColor }} />
        </View>
    )
}

function surfaceBadgeStyle(surface: string): { bg: string; border: string; text: string } {
    const s = surface.toLowerCase()
    if (s.includes("fire")) return { bg: "rgba(124,45,18,0.92)", border: "#fb923c", text: "#fed7aa" }
    if (s.includes("poison")) return { bg: "rgba(6,78,59,0.92)", border: "#34d399", text: "#a7f3d0" }
    if (s.includes("electr")) return { bg: "rgba(8,51,68,0.92)", border: "#22d3ee", text: "#cffafe" }
    if (s.includes("water") || s.includes("ice")) return { bg: "rgba(12,74,110,0.92)", border: "#38bdf8", text: "#bae6fd" }
    if (s.includes("oil")) return { bg: "rgba(28,25,23,0.92)", border: "#d97706", text: "#fde68a" }
    return { bg: "rgba(30,41,59,0.92)", border: "#64748b", text: "#e2e8f0" }
}

/** Sleek compact tactical unit card — frees maximum screen space for the 3D hex map. */
export function PortraitCard({ c }: { c: CharSnap }) {
    const portrait = icon(c.portraitKey)
    const isAlly = !c.isEnemy

    const bg = c.isDead
        ? "rgba(8, 12, 22, 0.55)"
        : c.isActive
            ? "rgba(15, 23, 42, 0.94)"
            : isAlly
                ? "rgba(9, 14, 26, 0.86)"
                : "rgba(26, 12, 14, 0.86)"
    const borderCol = c.isDead
        ? "#1e293b"
        : c.isActive
            ? "#fbbf24"
            : isAlly
                ? "#334155"
                : "#7f1d1d"

    return (
        <View
            className="rounded-lg mb-1.5"
            style={{
                width: 186,
                paddingLeft: 7,
                paddingRight: 7,
                paddingTop: 5,
                paddingBottom: 5,
                backgroundColor: bg,
                borderWidth: c.isActive ? 2 : 1,
                borderColor: borderCol,
                opacity: c.isDead ? 0.5 : 1,
            }}
        >
            {/* Header: compact portrait + Name/Lv + Class/Elevation */}
            <View className="flex-row items-center mb-1">
                <View
                    className="rounded bg-slate-900 items-center justify-center overflow-hidden mr-1.5"
                    style={{
                        width: 30,
                        height: 30,
                        borderWidth: 1,
                        borderColor: c.isActive ? "#fbbf24" : isAlly ? "#475569" : "#991b1b",
                        flexShrink: 0,
                    }}
                >
                    {portrait ? (
                        <Image sprite={portrait} style={{ width: 28, height: 28 }} />
                    ) : (
                        <Text className="font-bold text-amber-300" style={{ fontSize: 10 }} text={c.name.slice(0, 2).toUpperCase()} />
                    )}
                </View>

                <View className="flex-1">
                    <View className="flex-row items-center justify-between">
                        <Text
                            className="font-bold"
                            style={{ fontSize: 11, color: c.isActive ? "#fde68a" : isAlly ? "#f1f5f9" : "#fecaca" }}
                            text={c.name}
                        />
                        <Text style={{ fontSize: 10, color: "#94a3b8" }} text={`Lv${c.level}`} />
                    </View>
                    <View className="flex-row items-center">
                        <Text style={{ fontSize: 9, color: "#94a3b8" }} text={c.characterClass} />
                        {c.elevation > 0 && (
                            <View className="rounded px-1 ml-1" style={{ backgroundColor: "rgba(120,53,15,0.9)" }}>
                                <Text className="font-bold" style={{ fontSize: 8, color: "#fcd34d" }} text={`▲+${c.elevation}`} />
                            </View>
                        )}
                        {c.isDead && (
                            <View className="rounded px-1 ml-1" style={{ backgroundColor: "rgba(127,29,29,0.95)" }}>
                                <Text className="font-bold" style={{ fontSize: 8, color: "#fca5a5" }} text="DEAD" />
                            </View>
                        )}
                    </View>
                </View>
            </View>

            {/* Compact Vital Bars */}
            <View className="flex-row items-center mb-0.5">
                <Text className="font-bold" style={{ fontSize: 9, color: "#fca5a5", width: 22 }} text="HP" />
                <Bar value={c.hp} max={c.maxHp} fillColor="#ef4444" trackColor="rgba(69,10,10,0.9)" />
                <Text className="text-right" style={{ fontSize: 9, color: "#e2e8f0", width: 38, marginLeft: 4 }} text={`${c.hp}/${c.maxHp}`} />
            </View>

            {c.maxPhysArmor > 0 && (
                <View className="flex-row items-center mb-0.5">
                    <Text className="font-bold" style={{ fontSize: 9, color: "#fcd34d", width: 22 }} text="PH" />
                    <Bar value={c.physArmor} max={c.maxPhysArmor} fillColor="#fbbf24" trackColor="rgba(69,26,3,0.85)" />
                    <Text className="text-right" style={{ fontSize: 9, color: "#cbd5e1", width: 38, marginLeft: 4 }} text={`${c.physArmor}/${c.maxPhysArmor}`} />
                </View>
            )}

            {c.maxMagicArmor > 0 && (
                <View className="flex-row items-center mb-0.5">
                    <Text className="font-bold" style={{ fontSize: 9, color: "#7dd3fc", width: 22 }} text="MG" />
                    <Bar value={c.magicArmor} max={c.maxMagicArmor} fillColor="#38bdf8" trackColor="rgba(12,74,110,0.85)" />
                    <Text className="text-right" style={{ fontSize: 9, color: "#cbd5e1", width: 38, marginLeft: 4 }} text={`${c.magicArmor}/${c.maxMagicArmor}`} />
                </View>
            )}

            {/* Inline AP pips + MP */}
            <View
                className="flex-row items-center justify-between"
                style={{ marginTop: 2, paddingTop: 2, borderTopWidth: 1, borderTopColor: "rgba(51,65,85,0.65)" }}
            >
                <View className="flex-row items-center">
                    {Array.from({ length: Math.min(6, c.maxAp) }).map((_, i) => (
                        <View
                            key={i}
                            className="rounded-sm mr-0.5"
                            style={{
                                width: 7,
                                height: 7,
                                backgroundColor: i < c.ap ? "#34d399" : "#1e293b",
                                borderWidth: 1,
                                borderColor: i < c.ap ? "#a7f3d0" : "#334155",
                            }}
                        />
                    ))}
                    <Text style={{ fontSize: 9, color: "#6ee7b7", marginLeft: 4 }} text={`${c.ap}AP`} />
                </View>
                <Text style={{ fontSize: 9, color: "#7dd3fc" }} text={`${c.mp}MP`} />
            </View>

            {/* Surface / Status Chips (only when active) */}
            {(c.statuses.length > 0 || c.surface || c.cloud) && (
                <View className="flex-row flex-wrap mt-1">
                    {c.surface && (() => {
                        const st = surfaceBadgeStyle(c.surface)
                        return (
                            <View className="rounded px-1 mr-1 mb-0.5" style={{ backgroundColor: st.bg, borderWidth: 1, borderColor: st.border }}>
                                <Text className="font-bold" style={{ fontSize: 8, color: st.text }} text={c.surface} />
                            </View>
                        )
                    })()}
                    {c.cloud && (() => {
                        const st = surfaceBadgeStyle(c.cloud)
                        return (
                            <View className="rounded px-1 mr-1 mb-0.5" style={{ backgroundColor: st.bg, borderWidth: 1, borderColor: st.border }}>
                                <Text style={{ fontSize: 8, color: st.text }} text={c.cloud} />
                            </View>
                        )
                    })()}
                    {c.statuses.map((s) => (
                        <View key={s} className="rounded px-1 mr-1 mb-0.5" style={{ backgroundColor: "rgba(88,28,135,0.9)", borderWidth: 1, borderColor: "#c084fc" }}>
                            <Text className="font-bold" style={{ fontSize: 8, color: "#e9d5ff" }} text={s.toUpperCase()} />
                        </View>
                    ))}
                </View>
            )}
        </View>
    )
}
