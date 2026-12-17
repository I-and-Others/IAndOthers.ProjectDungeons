import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { BattleState } from "../types"

function shortTurnName(name: string): string {
    if (name === "Skeleton Warrior") return "Sk. War"
    if (name === "Skeleton Rogue") return "Sk. Rog"
    if (name === "Skeleton Archer") return "Sk. Arc"
    if (name === "Skeleton Mage") return "Sk. Mag"
    if (name === "Dire Bear") return "Bear"
    return name.length > 8 ? name.slice(0, 8) : name
}

export function TurnOrderBar({ state }: { state: BattleState }) {
    const coinSprite = icon("iconset.menu.02.gems")
    const flagSprite = icon("title.flag.01.shadow.navy")
    const brandLogo = icon("brand.logo")

    return (
        <View className="flex-row items-center justify-between px-4 pt-3">
            {/* Round Badge + Brand Crest */}
            <View className="relative bg-slate-950/92 border border-amber-500/55 rounded-xl px-3 py-1.5 flex-row items-center overflow-hidden">
                {flagSprite && <Image sprite={flagSprite} className="absolute inset-0 w-full h-full opacity-30" />}
                {brandLogo && <Image sprite={brandLogo} style={{ width: 32, height: 32, marginRight: 8, flexShrink: 0 }} />}
                <View>
                    <Text className="text-xs font-bold text-amber-300" text={`ROUND ${state.round}`} />
                    <Text className="text-xs text-slate-300" text="Turn Order" />
                </View>
            </View>

            {/* Initiative Ribbon */}
            <View className="flex-row items-center bg-slate-950/90 border border-amber-500/40 rounded-xl px-3 py-1.5">
                {state.turnOrder.map((t, i) => {
                    const spr = icon(t.portraitKey)
                    const border = t.isActive
                        ? "border-2 border-amber-400 bg-amber-950/60"
                        : t.isEnemy
                            ? "border border-red-800/80 bg-stone-950"
                            : "border border-slate-600 bg-slate-900"
                    return (
                        <View key={`${t.name}-${i}`} className="items-center mx-1">
                            <View className={`w-10 h-10 rounded-lg items-center justify-center overflow-hidden ${border}`}>
                                {spr ? (
                                    <Image sprite={spr} className="w-9 h-9" />
                                ) : (
                                    <Text className="text-xs font-bold text-slate-200" text={t.name.slice(0, 2).toUpperCase()} />
                                )}
                            </View>
                            <Text
                                className={`text-xs mt-0.5 ${t.isActive ? "text-amber-300 font-bold" : t.isEnemy ? "text-red-300" : "text-slate-300"}`}
                                text={shortTurnName(t.name)}
                            />
                        </View>
                    )
                })}
            </View>

            {/* Gold + Mute + Retreat */}
            <View className="flex-row items-center">
                <View className="bg-slate-950/90 border border-amber-500/50 rounded-lg px-3 py-1.5 flex-row items-center mr-2">
                    {coinSprite && <Image sprite={coinSprite} className="w-4 h-4 mr-1.5" />}
                    <Text className="text-sm font-bold text-amber-300" text={`${state.gold}g`} />
                </View>

                <Button
                    className="border border-slate-500 rounded-lg mr-2 items-center justify-center"
                    style={{ backgroundColor: "#0f172a", paddingLeft: 10, paddingRight: 10, paddingTop: 6, paddingBottom: 6 }}
                    onClick={() => bridge()?.ToggleMute()}
                >
                    <Text className="text-xs font-bold text-slate-100" text={state.muted ? "SFX: OFF" : "SFX: ON"} />
                </Button>

                {state.phase === "battle" && (
                    <Button
                        className="border border-red-600/80 rounded-lg mr-2 items-center justify-center"
                        style={{ backgroundColor: "#1c1917", paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6 }}
                        onClick={() => bridge()?.RetreatToTown()}
                    >
                        <Text className="text-xs font-bold text-red-200" text="Retreat" />
                    </Button>
                )}

                <Button
                    className="border border-amber-500/70 rounded-lg items-center justify-center"
                    style={{ backgroundColor: "#0f172a", paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6 }}
                    onClick={() => bridge()?.TogglePause()}
                >
                    <Text className="text-xs font-bold text-amber-300" text="Menu [Esc]" />
                </Button>
            </View>
        </View>
    )
}
