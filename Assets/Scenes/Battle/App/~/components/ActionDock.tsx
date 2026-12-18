import { useState } from "react"
import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { BattleState, SkillSlot } from "../types"

function elementColors(element: string): { border: string; badge: string; text: string } {
    switch (element) {
        case "Fire":
            return { border: "border-orange-500", badge: "bg-orange-950 border-orange-500/70", text: "text-orange-300" }
        case "Water":
            return { border: "border-sky-400", badge: "bg-sky-950 border-sky-400/70", text: "text-sky-300" }
        case "Air":
            return { border: "border-cyan-400", badge: "bg-cyan-950 border-cyan-400/70", text: "text-cyan-200" }
        case "Poison":
            return { border: "border-emerald-500", badge: "bg-emerald-950 border-emerald-500/70", text: "text-emerald-300" }
        case "Earth":
            return { border: "border-amber-600", badge: "bg-amber-950 border-amber-600/70", text: "text-amber-300" }
        case "Holy":
            return { border: "border-yellow-300", badge: "bg-yellow-950 border-yellow-400/70", text: "text-yellow-200" }
        case "Shadow":
            return { border: "border-purple-500", badge: "bg-purple-950 border-purple-500/70", text: "text-purple-300" }
        default:
            return { border: "border-slate-500", badge: "bg-slate-900 border-slate-600", text: "text-slate-300" }
    }
}

export function ActionDock({ state }: { state: BattleState }) {
    const [hoveredSkill, setHoveredSkill] = useState<SkillSlot | null>(null)

    const active = state.party.find((c) => c.isActive) ?? state.enemies.find((c) => c.isActive)
    if (!active || active.isEnemy || state.phase !== "battle") {
        return (
            <View className="bg-slate-950/90 border border-red-800/70 rounded-xl px-6 py-3">
                <Text className="text-sm font-bold text-red-200" text={active ? `${active.name} (Enemy) acting...` : "Waiting..."} />
            </View>
        )
    }

    const activeSkill = hoveredSkill ?? (state.selectedSkillIndex >= 0 ? active.skills.find((s) => s.index === state.selectedSkillIndex) ?? null : null)

    return (
        <View className="items-center">
            {/* Hover / Selected Skill Tooltip Card */}
            {activeSkill && (
                <View className="w-96 bg-slate-950/95 border-2 border-amber-500/60 rounded-xl px-4 py-2.5 mb-2">
                    <View className="flex-row items-center justify-between mb-1">
                        <Text className="text-sm font-bold text-amber-200" text={activeSkill.name} />
                        <View className={`border rounded px-2 py-0.5 ${elementColors(activeSkill.element).badge}`}>
                            <Text className={`text-xs font-bold ${elementColors(activeSkill.element).text}`} text={activeSkill.element.toUpperCase()} />
                        </View>
                    </View>
                    <Text className="text-xs text-slate-300 mb-1.5" text={activeSkill.description} />
                    <View className="flex-row flex-wrap">
                        <Text className="text-xs font-bold text-emerald-300 mr-3" text={`Cost: ${activeSkill.apCost} AP`} />
                        <Text className="text-xs font-bold text-amber-300 mr-3" text={`Power: ${activeSkill.power}`} />
                        <Text className="text-xs text-sky-300 mr-3" text={`Range: ${activeSkill.range}`} />
                        {activeSkill.aoeRadius > 0 && (
                            <Text className="text-xs font-bold text-orange-300 mr-3" text={`AoE: ${activeSkill.aoeRadius} hex`} />
                        )}
                        {activeSkill.surfaceApplied && (
                            <Text className="text-xs font-bold text-cyan-300" text={`Surface: ${activeSkill.surfaceApplied}`} />
                        )}
                    </View>
                </View>
            )}

            {/* Main Action Bar */}
            <View
                className="rounded-2xl px-3 py-2 flex-row items-center"
                style={{
                    backgroundColor: "rgba(9, 14, 26, 0.92)",
                    borderWidth: 2,
                    borderColor: "rgba(245, 180, 65, 0.55)",
                }}
            >
                {/* Active Hero Badge */}
                <View className="pr-2.5 mr-2.5 border-r border-slate-800">
                    <Text className="font-bold text-amber-300" style={{ fontSize: 11 }} text={active.name} />
                    <Text className="font-bold text-emerald-300" style={{ fontSize: 10 }} text={`AP ${active.ap}/${active.maxAp}`} />
                    <Text className="text-sky-300" style={{ fontSize: 10 }} text={`MP ${active.mp}/${active.maxMp}`} />
                </View>

                {/* Skill Slots */}
                <View className="flex-row items-center mr-1.5">
                    {active.skills.map((s) => {
                        const spr = icon(s.iconKey)
                        const isSelected = state.selectedSkillIndex === s.index
                        const colors = elementColors(s.element)
                        const frameCls = isSelected
                            ? "border-2 border-amber-300 bg-amber-950/70"
                            : s.canUse
                                ? `border-2 ${colors.border} bg-slate-900`
                                : "border border-slate-800 bg-slate-950 opacity-45"

                        return (
                            <View
                                key={s.index}
                                className="items-center mr-1.5"
                                style={{ width: 66, flexShrink: 0 }}
                                onMouseEnter={() => setHoveredSkill(s)}
                                onMouseLeave={() => setHoveredSkill((prev) => (prev?.index === s.index ? null : prev))}
                            >
                                <Button
                                    className={`relative rounded-xl items-center justify-center overflow-hidden ${frameCls}`}
                                    style={{ width: 48, height: 48 }}
                                    disabled={!s.canUse}
                                    onClick={() => bridge()?.SelectSkill(s.index)}
                                >
                                    {spr ? (
                                        <Image sprite={spr} style={{ width: 38, height: 38 }} />
                                    ) : (
                                        <Text className="text-xs font-bold text-amber-200" text={s.name.slice(0, 3).toUpperCase()} />
                                    )}

                                    <View className="absolute top-0.5 left-1 bg-slate-950/90 rounded px-1">
                                        <Text className="text-xs font-bold text-slate-300" text={`${s.index + 1}`} />
                                    </View>

                                    <View className="absolute bottom-0.5 right-0.5 bg-emerald-950/95 border border-emerald-500/60 rounded px-1">
                                        <Text className="text-xs font-bold text-emerald-300" text={`${s.apCost}`} />
                                    </View>

                                    {s.cooldown > 0 && (
                                        <View className="absolute inset-0 bg-slate-950/80 items-center justify-center">
                                            <Text className="text-sm font-bold text-amber-300" text={`CD ${s.cooldown}`} />
                                        </View>
                                    )}
                                </Button>
                                <Text
                                    className={`mt-0.5 text-center ${isSelected ? "text-amber-300 font-bold" : "text-slate-200"}`}
                                    style={{ fontSize: 10, whiteSpace: "normal", maxWidth: 74 }}
                                    text={s.name}
                                />
                            </View>
                        )
                    })}
                </View>

                {/* Combat Consumables */}
                {state.consumables && state.consumables.length > 0 && (
                    <View className="flex-row items-center pl-3 mr-3 border-l border-slate-800">
                        {state.consumables.slice(0, 3).map((item) => {
                            const spr = icon(item.iconKey)
                            return (
                                <Button
                                    key={item.inventoryIndex}
                                    className="w-11 h-11 rounded-lg border border-emerald-500/60 bg-emerald-950/50 items-center justify-center mr-1.5"
                                    disabled={active.ap < 1}
                                    onClick={() => bridge()?.UseConsumable(item.inventoryIndex)}
                                >
                                    {spr ? (
                                        <Image sprite={spr} className="w-8 h-8" />
                                    ) : (
                                        <Text className="text-xs font-bold text-emerald-200" text={item.name.slice(0, 3)} />
                                    )}
                                </Button>
                            )
                        })}
                    </View>
                )}

                {/* Controls */}
                <View className="flex-row items-center pl-2 border-l border-slate-800">
                    {state.selectedSkillIndex >= 0 && (
                        <Button
                            className="bg-slate-800 border border-slate-600 rounded-xl px-3 py-2.5 mr-2"
                            onClick={() => bridge()?.CancelSkill()}
                        >
                            <Text className="text-xs font-bold text-slate-200" text="Cancel [Esc]" />
                        </Button>
                    )}

                    <Button
                        className="bg-amber-600 border-2 border-amber-300 rounded-xl px-4 py-2.5"
                        onClick={() => bridge()?.EndTurn()}
                    >
                        <Text className="text-xs font-bold text-slate-950" text="End Turn [Space]" />
                    </Button>
                </View>
            </View>
        </View>
    )
}
