import { useState, useEffect, useRef, useCallback } from "react"
import { render, View, Label, Text, Button, Image, ScrollView, ScreenProvider } from "onejs-react"
import "onejs:tailwind"

// ============================================================================
// Hex Heroes — OneJS battle HUD (React 19 + Tailwind + GUI_Parts sprites)
// The C# side is ProjectDungeons.UI.UIBridge; state flows as JSON snapshots.
// ============================================================================

type SkillSlot = {
    index: number; id: string; name: string; iconKey: string;
    apCost: number; cooldown: number; range: number; canUse: boolean; description: string;
}

type CharSnap = {
    name: string; characterClass: string; level: number;
    hp: number; maxHp: number;
    physArmor: number; maxPhysArmor: number;
    magicArmor: number; maxMagicArmor: number;
    ap: number; maxAp: number; mp: number; maxMp: number;
    isActive: boolean; isDead: boolean; isEnemy: boolean;
    portraitKey: string; statuses: string[]; skills: SkillSlot[];
}

type BattleState = {
    phase: string; message: string; countdown: number; gold: number;
    party: CharSnap[]; enemies: CharSnap[]; turnOrder: TurnEntry[];
    log: string[];
}

type TurnEntry = { name: string; isActive: boolean; isEnemy: boolean; portraitKey: string }

const bridge = () => {
    // In edit-mode preview the game assemblies aren't reachable from QuickJS —
    // swallow that so the HUD renders its "Press Play" state instead of erroring.
    try { return CS.ProjectDungeons.UI.UIBridge.Instance } catch { return null }
}

const SPRITE_CACHE: Record<string, any> = {}
function icon(key: string): any {
    if (!key) return null
    if (SPRITE_CACHE[key]) return SPRITE_CACHE[key]
    const b = bridge()
    if (!b) return null
    const sprite = b.GetIcon(key)
    if (sprite) SPRITE_CACHE[key] = sprite
    return sprite || null
}

// --- state hook: event-driven refresh with a polling fallback ---
function useBattleState(): BattleState | null {
    const [state, setState] = useState<BattleState | null>(null)
    const handlerRef = useRef<(json: string) => void>(() => {})

    useEffect(() => {
        const parse = (json: string) => {
            try { setState(JSON.parse(json)) } catch { /* keep last state */ }
        }
        handlerRef.current = parse

        const refresh = () => {
            const b = bridge()
            if (b) parse(b.GetBattleStateJson())
            else setState(null)
        }
        refresh()
        const poll = setInterval(refresh, 350)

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

// --- combat log feed ---
function useLog(): string[] {
    const [entries, setEntries] = useState<string[]>([])
    const handlerRef = useRef<(json: string) => void>(() => {})
    useEffect(() => {
        const parse = (json: string) => {
            try { setEntries(JSON.parse(json).entries || []) } catch { /* ignore */ }
        }
        handlerRef.current = parse
        const b = bridge()
        if (b) b.add_OnLogChanged(handlerRef.current)
        return () => {
            const bb = bridge()
            if (bb) bb.remove_OnLogChanged(handlerRef.current)
        }
    }, [])
    return entries
}

// ============================================================================
// Small UI atoms
// ============================================================================

function Bar({ value, max, color, height = 10 }: { value: number; max: number; color: string; height?: number }) {
    const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0
    return (
        <View style={{ width: "100%", height, backgroundColor: "rgba(0,0,0,0.55)", borderRadius: 3, overflow: "hidden" }}>
            <View style={{ width: `${pct}%`, height: "100%", backgroundColor: color, borderRadius: 3 }} />
        </View>
    )
}

function StatusChips({ statuses }: { statuses: string[] }) {
    if (!statuses || statuses.length === 0) return null
    const colors: Record<string, string> = {
        Burn: "rgba(255,120,40,0.9)", Wet: "rgba(60,130,255,0.9)", Chill: "rgba(150,220,255,0.9)",
        Stun: "rgba(255,220,60,0.9)", Poison: "rgba(80,200,70,0.9)",
    }
    return (
        <View className="flex flex-row" style={{ flexWrap: "wrap" }}>
            {statuses.map((s) => (
                <Text key={s} className="text-[9px] font-bold text-black px-[5] py-[1] rounded-sm mr-[3] mb-[2]"
                    style={{ backgroundColor: colors[s] || "rgba(200,200,200,0.8)" }}>
                    {s.toUpperCase()}
                </Text>
            ))}
        </View>
    )
}

// ============================================================================
// Character card (party + enemies)
// ============================================================================

function PortraitCard({ c }: { c: CharSnap }) {
    const borderW = c.isActive ? 2 : 1
    const borderC = c.isActive ? "rgba(255,215,80,1)" : c.isDead ? "rgba(80,80,80,0.6)" : "rgba(255,255,255,0.15)"
    const portrait = icon(c.portraitKey)

    return (
        <View className="rounded-md p-[6] mb-[6]" pickingMode="Ignore" style={{
            width: 210, borderWidth: borderW, borderColor: borderC, backgroundColor: c.isEnemy
                ? "rgba(90,20,20,0.75)" : "rgba(20,30,50,0.78)",
            opacity: c.isDead ? 0.45 : 1,
        }}>
            <View className="flex flex-row items-center">
                <View style={{ width: 34, height: 34, borderRadius: 17, overflow: "hidden", backgroundColor: "rgba(0,0,0,0.5)", marginRight: 6, alignItems: "center", justifyContent: "center" }}>
                    {portrait
                        ? <Image sprite={portrait} style={{ width: 34, height: 34 }} scaleMode="ScaleAndCrop" />
                        : <Text className="text-white font-bold text-sm">{c.name.charAt(0)}</Text>}
                </View>
                <View className="flex-1">
                    <View className="flex flex-row items-center justify-between">
                        <Label className="text-white font-bold text-[12px]" text={c.name} />
                        <Label className="text-amber-300 text-[10px]" text={`Lv ${c.level}`} />
                    </View>
                    <Label className="text-gray-400 text-[9px]" text={c.characterClass} />
                </View>
            </View>

            <View className="mt-[4]">
                <View className="flex flex-row items-center justify-between mb-[2]">
                    <Text className="text-[8px] text-red-300 font-bold">HP</Text>
                    <Text className="text-[8px] text-white">{c.hp}/{c.maxHp}</Text>
                </View>
                <Bar value={c.hp} max={c.maxHp} color="rgba(220,60,60,0.95)" />
                <View className="flex flex-row items-center justify-between mt-[2] mb-[2]">
                    <Text className="text-[8px] text-sky-300 font-bold">PHY</Text>
                    <Text className="text-[8px] text-white">{c.physArmor}/{c.maxPhysArmor}</Text>
                </View>
                <Bar value={c.physArmor} max={c.maxPhysArmor} color="rgba(90,140,220,0.95)" height={6} />
                <View className="flex flex-row items-center justify-between mt-[2] mb-[2]">
                    <Text className="text-[8px] text-purple-300 font-bold">MAG</Text>
                    <Text className="text-[8px] text-white">{c.magicArmor}/{c.maxMagicArmor}</Text>
                </View>
                <Bar value={c.magicArmor} max={c.maxMagicArmor} color="rgba(150,90,220,0.95)" height={6} />
            </View>

            <View className="flex flex-row items-center mt-[4]">
                {!c.isEnemy && Array.from({ length: c.maxAp }).map((_, i) => (
                    <View key={i} style={{
                        width: 9, height: 9, borderRadius: 5, marginRight: 3,
                        backgroundColor: i < c.ap ? "rgba(120,220,120,1)" : "rgba(120,120,120,0.35)",
                    }} />
                ))}
                <Text className="text-[9px] text-gray-300 ml-auto" text={`⚔ ${c.mp}/${c.maxMp}`} />
                <StatusChips statuses={c.statuses} />
            </View>
        </View>
    )
}

// ============================================================================
// Skill bar
// ============================================================================

function SkillSlotView({ slot, disabled }: { slot: SkillSlot; disabled: boolean }) {
    const sprite = icon(slot.iconKey)
    const onCooldown = slot.cooldown > 0

    return (
        <View onClick={() => !disabled && !onCooldown && bridge() && bridge().SelectSkill(slot.index)}
            className="rounded-lg mx-[4]" style={{
                width: 74, height: 84,
                borderWidth: 1, borderColor: slot.canUse && !disabled ? "rgba(255,215,80,0.6)" : "rgba(255,255,255,0.12)",
                backgroundColor: "rgba(15,20,35,0.85)",
                opacity: disabled || onCooldown ? 0.4 : 1,
                alignItems: "center", justifyContent: "center",
            }}>
            <View style={{ width: 48, height: 48, borderRadius: 8, overflow: "hidden", backgroundColor: "rgba(0,0,0,0.5)", alignItems: "center", justifyContent: "center" }}>
                {sprite ? <Image sprite={sprite} style={{ width: 44, height: 44 }} /> : <Text className="text-white text-[16px] font-bold">{slot.name.charAt(0)}</Text>}
            </View>
            <Label className="text-white text-[9px] mt-[3] text-center" text={slot.name} />
            <View className="flex flex-row items-center justify-between px-[2]" style={{ width: "100%" }}>
                <Text className="text-emerald-300 text-[9px] font-bold">{slot.apCost} AP</Text>
                {onCooldown && <Text className="text-orange-300 text-[9px] font-bold">{slot.cooldown}</Text>}
                {slot.index > 0 && !onCooldown && <Text className="text-gray-400 text-[8px]">{slot.range} rng</Text>}
            </View>
        </View>
    )
}

function SkillBar({ active }: { active: CharSnap | null }) {
    if (!active) return null
    return (
        <View className="flex flex-row items-end">
            {active.skills.map((slot) => (
                <SkillSlotView key={slot.index} slot={slot} disabled={!active.isActive} />
            ))}
        </View>
    )
}

// ============================================================================
// Panels
// ============================================================================

function TurnOrderStrip({ order }: { order: TurnEntry[] }) {
    if (!order || order.length === 0) return null
    return (
        <View className="flex flex-row items-center" pickingMode="Ignore">
            {order.map((t, i) => {
                const portrait = icon(t.portraitKey)
                return (
                    <View key={i} className="flex flex-col items-center mx-[6]">
                        <View style={{
                            width: 36, height: 36, borderRadius: 18, overflow: "hidden",
                            borderWidth: 2,
                            borderColor: t.isActive
                                ? "rgba(255,215,80,1)"
                                : t.isEnemy ? "rgba(220,60,60,0.9)" : "rgba(255,255,255,0.25)",
                            backgroundColor: "rgba(10,15,28,0.85)",
                            alignItems: "center", justifyContent: "center",
                        }}>
                            {portrait
                                ? <Image sprite={portrait} style={{ width: 32, height: 32 }} scaleMode="ScaleAndCrop" />
                                : <Text className="text-white text-[13px] font-bold">{t.name.charAt(0)}</Text>}
                        </View>
                        <Text className="text-[8px] mt-[2]" style={{
                            color: t.isActive ? "rgba(255,215,80,1)" : t.isEnemy ? "rgba(230,120,120,0.9)" : "rgba(220,220,220,0.8)",
                        }}>{t.name}</Text>
                    </View>
                )
            })}
        </View>
    )
}

function GameOverOverlay({ state }: { state: BattleState }) {
    if (state.phase !== "gameover") return null
    const victory = state.message.includes("Victory")
    return (
        <View style={{
            position: "absolute", left: 0, right: 0, top: 0, bottom: 0,
            backgroundColor: "rgba(5,8,15,0.82)", alignItems: "center", justifyContent: "center",
        }}>
            <View className="rounded-2xl px-[48] py-[32] items-center"
                style={{ backgroundColor: victory ? "rgba(30,60,30,0.95)" : "rgba(70,20,20,0.95)", borderWidth: 2, borderColor: victory ? "rgba(150,220,120,0.7)" : "rgba(220,90,90,0.7)" }}>
                <Label className="text-white font-bold text-[34px] mb-[8]" text={victory ? "VICTORY" : "DEFEAT"} />
                <Label className="text-gray-200 text-[15px] mb-[12]" text={state.message} />
                {victory ? (
                    <Button
                        className="px-[24] py-[10] rounded-lg mt-[4]"
                        text="Return to Town"
                        onClick={() => bridge() && bridge().ReturnToTown()}
                        style={{ backgroundColor: "rgba(60,140,70,0.95)", fontSize: 14, color: "white" }}
                    />
                ) : (
                    <Label className="text-gray-400 text-[12px]" text={`Returning to town in ${state.countdown.toFixed(1)}s...`} />
                )}
            </View>
        </View>
    )
}

// ============================================================================
// App
// ============================================================================

function App() {
    const state = useBattleState()
    const log = useLog()
    const [selectedSkill, setSelectedSkill] = useState<number | null>(null)

    const active = state && state.phase !== "idle"
        ? [...state.party, ...state.enemies].find((c) => c.isActive) || null
        : null

    if (!state) {
        return (
            <View className="flex-1 items-center justify-center" style={{ backgroundColor: "rgba(10,14,24,0.9)" }}>
                <Label className="text-gray-300 text-[16px]" text="Press Play to start the battle..." />
            </View>
        )
    }

    return (
        <View className="flex-1" pickingMode="Ignore" style={{ backgroundColor: "rgba(10,14,24,0.0)" }}>

            {/* Top: centered turn order strip + gold pill on the right */}
            <View className="flex flex-row items-center justify-center px-[16] pt-[10]" pickingMode="Ignore"
                style={{ position: "absolute", left: 0, right: 0, top: 0 }}>
                <TurnOrderStrip order={state.turnOrder} />
            </View>
            <View className="flex flex-row items-center rounded-full px-[12] py-[4]" pickingMode="Ignore"
                style={{ position: "absolute", right: 14, top: 10, backgroundColor: "rgba(10,15,28,0.8)" }}>
                <Text className="text-amber-300 font-bold text-[13px]">{state.gold}</Text>
                <Text className="text-amber-500 text-[11px] ml-[4]">⛃</Text>
            </View>

            {/* Left: party */}
            <View pickingMode="Ignore" style={{ position: "absolute", left: 14, top: 52, bottom: 120 }}>
                {state.party.map((c) => <PortraitCard key={c.name} c={c} />)}
            </View>

            {/* Right: enemies */}
            <View pickingMode="Ignore" style={{ position: "absolute", right: 14, top: 52, bottom: 120, alignItems: "flex-end" }}>
                {state.enemies.map((c) => <PortraitCard key={c.name} c={c} />)}
            </View>

            {/* Bottom: skill bar + retreat + end turn */}
            <View className="flex flex-row items-end justify-center" pickingMode="Ignore"
                style={{ position: "absolute", left: 0, right: 0, bottom: 14 }}>
                <SkillBar active={active} />
                <Button
                    className="ml-[12] px-[16] py-[10] rounded-lg"
                    text="Retreat"
                    onClick={() => bridge() && bridge().RetreatToTown()}
                    style={{
                        backgroundColor: "rgba(90,100,120,0.9)",
                        fontSize: 13, color: "white",
                        opacity: active ? 1 : 0.5,
                    }}
                />
                <Button
                    className="ml-[12] px-[18] py-[10] rounded-lg"
                    text={active ? "End Turn" : "Waiting..."}
                    onClick={() => bridge() && bridge().EndTurn()}
                    style={{
                        backgroundColor: "rgba(180,50,40,0.9)",
                        fontSize: 15, color: "white",
                        opacity: active ? 1 : 0.5,
                    }}
                />
            </View>

            {/* Bottom-right: combat log */}
            <View pickingMode="Ignore" style={{ position: "absolute", right: 14, bottom: 110, width: 300, alignItems: "flex-end" }}>
                {log.slice(0, 6).map((line, i) => (
                    <Text key={`${line}-${i}`} className="text-[10px] text-right mb-[2]"
                        style={{ color: i === 0 ? "rgba(255,240,180,0.95)" : "rgba(220,220,220,0.65)" }}>
                        {line}
                    </Text>
                ))}
            </View>

            <GameOverOverlay state={state} />
        </View>
    )
}

render(
    <ScreenProvider>
        <App />
    </ScreenProvider>,
    __root
)

export function onPlay() { }
export function onStop() { }
