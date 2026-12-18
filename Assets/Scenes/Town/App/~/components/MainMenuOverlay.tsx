import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { TownState } from "../types"

export function MainMenuOverlay({
    state,
    onOpenSettings,
}: {
    state: TownState
    onOpenSettings: () => void
}) {
    const logoSprite = icon("brand.logo")

    return (
        <View className="w-full h-full flex-row items-center justify-start px-10 py-6" pickingMode="Ignore">
            <View
                className="rounded-2xl px-6 py-5 items-center"
                style={{
                    width: 340,
                    backgroundColor: "rgba(9, 14, 26, 0.84)",
                    borderWidth: 2,
                    borderColor: "rgba(245, 180, 65, 0.72)",
                }}
            >
                {/* Transparent Hero Crest Game Logo */}
                {logoSprite ? (
                    <Image
                        sprite={logoSprite}
                        style={{ width: 176, height: 176, marginBottom: 4, flexShrink: 0 }}
                    />
                ) : (
                    <View className="items-center mb-2">
                        <Text className="text-xs font-bold text-amber-400 mb-1" text="TACTICAL ELEMENTAL RPG" />
                        <Text className="text-2xl font-bold text-amber-200 mb-1" text="HEX HEROES" />
                    </View>
                )}

                <Text
                    className="text-xs text-slate-300 text-center mb-3"
                    text="Procedural WFC Worlds • Elemental Combos • Tactics"
                />

                {/* Hero Roster Crest Preview */}
                <View className="flex-row items-center justify-center mb-4">
                    {state.party.map((m) => {
                        const spr = icon(m.portraitKey)
                        return (
                            <View key={m.name} className="items-center mx-1.5">
                                <View
                                    className="rounded-xl bg-slate-900 items-center justify-center overflow-hidden"
                                    style={{ width: 42, height: 42, borderWidth: 2, borderColor: "rgba(245, 158, 11, 0.65)" }}
                                >
                                    {spr ? (
                                        <Image sprite={spr} style={{ width: 38, height: 38 }} />
                                    ) : (
                                        <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                                    )}
                                </View>
                                <Text className="text-slate-200 mt-1" style={{ fontSize: 10 }} text={m.name} />
                            </View>
                        )
                    })}
                </View>

                <Button
                    className="w-full rounded-xl mb-2 items-center justify-center"
                    style={{ backgroundColor: "#d97706", borderWidth: 2, borderColor: "#fde68a", height: 40, flexShrink: 0 }}
                    onClick={() => bridge()?.EnterSanctuary()}
                >
                    <Text className="text-sm font-bold text-slate-950" text="ENTER SANCTUARY HUB" />
                </Button>

                <Button
                    className="w-full rounded-xl mb-2 items-center justify-center"
                    style={{ backgroundColor: "#047857", borderWidth: 2, borderColor: "#6ee7b7", height: 36, flexShrink: 0 }}
                    onClick={() => bridge()?.StartJourney()}
                >
                    <Text className="text-xs font-bold text-white" text="QUICK BATTLE (NEW MAP)" />
                </Button>

                <Button
                    className="w-full rounded-xl mb-2 items-center justify-center"
                    style={{ backgroundColor: "#1e293b", borderWidth: 1, borderColor: "#64748b", height: 34, flexShrink: 0 }}
                    onClick={onOpenSettings}
                >
                    <Text className="text-xs font-bold text-slate-100" text="SETTINGS & CONTROLS" />
                </Button>

                <Button
                    className="w-full rounded-xl items-center justify-center"
                    style={{ backgroundColor: "#1c1917", borderWidth: 1, borderColor: "#991b1b", height: 32, flexShrink: 0 }}
                    onClick={() => bridge()?.QuitGame()}
                >
                    <Text className="text-xs font-bold text-red-200" text="QUIT TO DESKTOP" />
                </Button>
            </View>
        </View>
    )
}
