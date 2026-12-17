import { View, Text, Image } from "onejs-react"
import { icon } from "../bridge"
import type { CharSnap } from "../types"

function Bar({ value, max, fillClass, trackClass }: { value: number; max: number; fillClass: string; trackClass: string }) {
    const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0
    return (
        <View className={`flex-1 h-2 rounded-sm overflow-hidden ${trackClass}`}>
            <View className={`h-full ${fillClass}`} style={{ width: `${pct}%` }} />
        </View>
    )
}

function surfaceBadgeColor(surface: string): string {
    const s = surface.toLowerCase()
    if (s.includes("fire")) return "bg-orange-900/90 border-orange-400/70 text-orange-200"
    if (s.includes("poison")) return "bg-emerald-950/90 border-emerald-400/70 text-emerald-200"
    if (s.includes("electr")) return "bg-cyan-950/90 border-cyan-300/80 text-cyan-100"
    if (s.includes("water") || s.includes("ice")) return "bg-sky-950/90 border-sky-400/70 text-sky-200"
    if (s.includes("oil")) return "bg-stone-900/90 border-amber-600/70 text-amber-200"
    return "bg-slate-800/90 border-slate-500/60 text-slate-200"
}

export function PortraitCard({ c }: { c: CharSnap }) {
    const portrait = icon(c.portraitKey)
    const frameBg = icon("itemframe.01.bg")
    const isAlly = !c.isEnemy

    const cardFrame = c.isDead
        ? "bg-slate-950/75 border-slate-800 opacity-50"
        : c.isActive
            ? "bg-slate-950/95 border-amber-400"
            : isAlly
                ? "bg-slate-950/90 border-slate-700"
                : "bg-stone-950/90 border-red-900/70"

    return (
        <View className={`w-60 rounded-lg border-2 p-2.5 mb-2 ${cardFrame}`}>
            <View className="flex-row items-center mb-2">
                <View className="relative w-11 h-11 rounded bg-slate-900 border border-slate-600 items-center justify-center overflow-hidden mr-2.5">
                    {frameBg && <Image sprite={frameBg} className="absolute inset-0 w-full h-full opacity-55" />}
                    {portrait ? (
                        <Image sprite={portrait} className="w-10 h-10" />
                    ) : (
                        <Text className="text-amber-300 font-bold text-sm" text={c.name.slice(0, 2).toUpperCase()} />
                    )}
                </View>

                <View className="flex-1">
                    <View className="flex-row items-center justify-between">
                        <Text
                            className={`font-bold text-xs ${c.isActive ? "text-amber-300" : isAlly ? "text-slate-100" : "text-red-200"}`}
                            text={c.name}
                        />
                        <Text className="text-xs text-slate-400" text={`Lv.${c.level}`} />
                    </View>

                    <View className="flex-row items-center mt-0.5">
                        <Text className="text-xs text-slate-400 mr-1.5" text={c.characterClass} />
                        {c.elevation > 0 && (
                            <View className="bg-amber-950/90 border border-amber-500/60 rounded px-1 mr-1">
                                <Text className="text-xs font-bold text-amber-300" text={`HIGH +${c.elevation}`} />
                            </View>
                        )}
                        {c.isDead && (
                            <View className="bg-red-950 border border-red-500/60 rounded px-1">
                                <Text className="text-xs font-bold text-red-300" text="DEAD" />
                            </View>
                        )}
                    </View>
                </View>
            </View>

            {/* Vitals */}
            <View className="flex-row items-center mb-1">
                <Text className="text-xs text-red-300 font-bold w-8" text="HP" />
                <Bar value={c.hp} max={c.maxHp} fillClass="bg-red-500" trackClass="bg-red-950/90" />
                <Text className="text-xs text-slate-200 w-12 text-right ml-1.5" text={`${c.hp}/${c.maxHp}`} />
            </View>

            {c.maxPhysArmor > 0 && (
                <View className="flex-row items-center mb-1">
                    <Text className="text-xs text-amber-300 font-bold w-8" text="PHY" />
                    <Bar value={c.physArmor} max={c.maxPhysArmor} fillClass="bg-amber-400" trackClass="bg-amber-950/80" />
                    <Text className="text-xs text-slate-300 w-12 text-right ml-1.5" text={`${c.physArmor}/${c.maxPhysArmor}`} />
                </View>
            )}

            {c.maxMagicArmor > 0 && (
                <View className="flex-row items-center mb-1">
                    <Text className="text-xs text-sky-300 font-bold w-8" text="MAG" />
                    <Bar value={c.magicArmor} max={c.maxMagicArmor} fillClass="bg-sky-400" trackClass="bg-sky-950/80" />
                    <Text className="text-xs text-slate-300 w-12 text-right ml-1.5" text={`${c.magicArmor}/${c.maxMagicArmor}`} />
                </View>
            )}

            {/* AP / MP & Tile Surface */}
            <View className="flex-row items-center justify-between mt-1 pt-1 border-t border-slate-800">
                <View className="flex-row items-center">
                    {Array.from({ length: Math.min(6, c.maxAp) }).map((_, i) => (
                        <View
                            key={i}
                            className={`w-2.5 h-2.5 rounded-sm mr-1 ${i < c.ap ? "bg-emerald-400 border border-emerald-200" : "bg-slate-800 border border-slate-700"}`}
                        />
                    ))}
                    <Text className="text-xs text-emerald-300 ml-1" text={`${c.ap} AP`} />
                </View>
                <Text className="text-xs text-sky-300" text={`${c.mp} MP`} />
            </View>

            {(c.statuses.length > 0 || c.surface || c.cloud) && (
                <View className="flex-row flex-wrap mt-1.5">
                    {c.surface && (
                        <View className={`border rounded px-1.5 py-0.5 mr-1 mb-0.5 ${surfaceBadgeColor(c.surface)}`}>
                            <Text className="text-xs font-bold" text={c.surface} />
                        </View>
                    )}
                    {c.cloud && (
                        <View className={`border rounded px-1.5 py-0.5 mr-1 mb-0.5 ${surfaceBadgeColor(c.cloud)}`}>
                            <Text className="text-xs" text={c.cloud} />
                        </View>
                    )}
                    {c.statuses.map((s) => (
                        <View key={s} className="bg-purple-950/90 border border-purple-500/60 rounded px-1.5 py-0.5 mr-1 mb-0.5">
                            <Text className="text-xs font-bold text-purple-200" text={s.toUpperCase()} />
                        </View>
                    ))}
                </View>
            )}
        </View>
    )
}
