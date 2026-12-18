import { render, View, Text, ScreenProvider } from "onejs-react"
import "onejs:tailwind"
import { useBattleState, useFloatingTexts, useHoveredHex } from "./bridge"
import { PortraitCard } from "./components/PortraitCard"
import { TurnOrderBar } from "./components/TurnOrderBar"
import { ActionDock } from "./components/ActionDock"
import { CombatLogPanel, HexInspector } from "./components/HexInspector"
import { FloatingTextOverlay, GameOverModal } from "./components/FloatingOverlay"
import { PauseSettingsModal } from "./components/PauseSettingsModal"

function BattleApp() {
    const state = useBattleState()
    const hoveredHex = useHoveredHex()
    const floatingTexts = useFloatingTexts()

    if (!state || state.phase === "idle") {
        return (
            <View className="w-full h-full items-center justify-center" pickingMode="Ignore">
                <View className="bg-slate-950/90 border border-amber-500/40 rounded-xl px-6 py-4">
                    <Text className="text-amber-300 font-bold text-base" text="Hex Heroes: Tactical Combat" />
                    <Text className="text-slate-400 text-xs mt-1" text="Press Play to start tactical battle." />
                </View>
            </View>
        )
    }

    return (
        <View className="w-full h-full justify-between" pickingMode="Ignore">
            {/* Floating Combat Numbers & Combo Alerts */}
            <FloatingTextOverlay items={floatingTexts} />

            {/* Top Turn Order Bar */}
            <TurnOrderBar state={state} />

            {/* Middle Flanking Columns: Compact Party (Left) + Enemies & Inspector (Right) */}
            <View className="flex-row justify-between px-3 flex-1 items-start mt-1.5" pickingMode="Ignore">
                <View pickingMode="Ignore">
                    {state.party.map((c, i) => (
                        <PortraitCard key={`party-${c.name}-${i}`} c={c} />
                    ))}
                </View>

                <View className="items-end" pickingMode="Ignore">
                    {state.enemies.map((c, i) => (
                        <PortraitCard key={`enemy-${c.name}-${i}`} c={c} />
                    ))}
                    <HexInspector hex={hoveredHex} />
                    <CombatLogPanel entries={state.log} />
                </View>
            </View>

            {/* Bottom DOS2 Skill & Consumable Dock */}
            <View className="items-center pb-3" pickingMode="Ignore">
                <ActionDock state={state} />
            </View>

            {/* Victory / Defeat Modal */}
            <GameOverModal state={state} />

            {/* Tactical Pause & Settings Modal */}
            <PauseSettingsModal state={state} />
        </View>
    )
}

render(
    <ScreenProvider>
        <BattleApp />
    </ScreenProvider>,
    __root
)

export function onPlay() { }
export function onStop() { }
