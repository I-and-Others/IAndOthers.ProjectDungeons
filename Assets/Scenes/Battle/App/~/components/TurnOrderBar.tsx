import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { BattleState } from "../types"

function shortTurnName(name: string): string {
    if (name === "Skeleton Warrior") return "Sk.War"
    if (name === "Skeleton Rogue") return "Sk.Rog"
    if (name === "Skeleton Archer") return "Sk.Arc"
    if (name === "Skeleton Mage") return "Sk.Mag"
    if (name === "Dire Bear") return "Bear"
    return name.length > 7 ? name.slice(0, 7) : name
}

export function TurnOrderBar({ state }: { state: BattleState }) {
    const coinSprite = icon("iconset.menu.02.gems")

    return (
        <View className="flex-row items-start justify-between px-3 pt-2.5" pickingMode="Ignore">
            {/* Left Camera Orbit Quick Buttons */}
            <View className="flex-row items-center" style={{ width: 200 }}>
                <Button
                    className="rounded-lg mr-1 items-center justify-center"
                    style={{
                        backgroundColor: "rgba(9, 14, 26, 0.88)",
                        borderWidth: 1,
                        borderColor: "#475569",
                        paddingLeft: 8,
                        paddingRight: 8,
                        paddingTop: 5,
                        paddingBottom: 5,
                    }}
                    onClick={() => bridge()?.OrbitCamera(-45)}
                >
                    <Text className="font-bold text-slate-200" style={{ fontSize: 11 }} text="⟲ Q" />
                </Button>
                <Button
                    className="rounded-lg mr-1 items-center justify-center"
                    style={{
                        backgroundColor: "rgba(9, 14, 26, 0.88)",
                        borderWidth: 1,
                        borderColor: "#475569",
                        paddingLeft: 8,
                        paddingRight: 8,
                        paddingTop: 5,
                        paddingBottom: 5,
                    }}
                    onClick={() => bridge()?.OrbitCamera(45)}
                >
                    <Text className="font-bold text-slate-200" style={{ fontSize: 11 }} text="E ⟳" />
                </Button>
                <Button
                    className="rounded-lg items-center justify-center"
                    style={{
                        backgroundColor: "rgba(9, 14, 26, 0.88)",
                        borderWidth: 1,
                        borderColor: "#334155",
                        paddingLeft: 7,
                        paddingRight: 7,
                        paddingTop: 5,
                        paddingBottom: 5,
                    }}
                    onClick={() => bridge()?.ResetCamera()}
                >
                    <Text className="text-slate-300" style={{ fontSize: 10 }} text="Reset" />
                </Button>
            </View>

            {/* Centered Unified Round Crest + Initiative Ribbon */}
            <View
                className="flex-row items-center rounded-xl px-2.5 py-1.5"
                style={{
                    backgroundColor: "rgba(9, 14, 26, 0.90)",
                    borderWidth: 2,
                    borderColor: "rgba(245, 180, 65, 0.58)",
                }}
            >
                {/* Clean Integrated Round Badge */}
                <View
                    className="items-center justify-center rounded-lg mr-2.5 px-2.5 py-1"
                    style={{
                        backgroundColor: "rgba(180, 83, 9, 0.30)",
                        borderWidth: 1,
                        borderColor: "#f59e0b",
                        minWidth: 62,
                    }}
                >
                    <Text
                        className="font-bold"
                        style={{ fontSize: 9, color: "#fde68a", letterSpacing: 1 }}
                        text="ROUND"
                    />
                    <Text
                        className="font-bold"
                        style={{ fontSize: 18, color: "#fbbf24", marginTop: -2 }}
                        text={`${state.round}`}
                    />
                </View>

                {/* Vertical Divider */}
                <View style={{ width: 1, height: 34, backgroundColor: "rgba(100, 116, 139, 0.45)", marginRight: 6 }} />

                {/* Turn Order Portraits */}
                {state.turnOrder.map((t, i) => {
                    const spr = icon(t.portraitKey)
                    return (
                        <View key={`${t.name}-${i}`} className="items-center mx-1">
                            <View
                                className="rounded-lg items-center justify-center overflow-hidden"
                                style={{
                                    width: t.isActive ? 36 : 30,
                                    height: t.isActive ? 36 : 30,
                                    backgroundColor: t.isActive ? "rgba(120,53,15,0.65)" : t.isEnemy ? "#1c1917" : "#0f172a",
                                    borderWidth: t.isActive ? 2 : 1,
                                    borderColor: t.isActive ? "#fbbf24" : t.isEnemy ? "#991b1b" : "#475569",
                                }}
                            >
                                {spr ? (
                                    <Image sprite={spr} style={{ width: t.isActive ? 32 : 26, height: t.isActive ? 32 : 26 }} />
                                ) : (
                                    <Text className="font-bold text-slate-200" style={{ fontSize: 10 }} text={t.name.slice(0, 2).toUpperCase()} />
                                )}
                            </View>
                            <Text
                                className={t.isActive ? "font-bold" : ""}
                                style={{
                                    fontSize: 9,
                                    marginTop: 1,
                                    color: t.isActive ? "#fde68a" : t.isEnemy ? "#fca5a5" : "#cbd5e1",
                                }}
                                text={shortTurnName(t.name)}
                            />
                        </View>
                    )
                })}
            </View>

            {/* Right Utility Pills: Gold + Mute + Retreat + Menu */}
            <View className="flex-row items-center justify-end" style={{ width: 250 }}>
                <View
                    className="rounded-lg px-2 py-1 flex-row items-center mr-1.5"
                    style={{ backgroundColor: "rgba(9, 14, 26, 0.88)", borderWidth: 1, borderColor: "rgba(245, 158, 11, 0.55)" }}
                >
                    {coinSprite && <Image sprite={coinSprite} style={{ width: 13, height: 13, marginRight: 4 }} />}
                    <Text className="font-bold text-amber-300" style={{ fontSize: 11 }} text={`${state.gold}g`} />
                </View>

                <Button
                    className="rounded-lg mr-1.5 items-center justify-center"
                    style={{ backgroundColor: "rgba(15,23,42,0.92)", borderWidth: 1, borderColor: "#475569", paddingLeft: 7, paddingRight: 7, paddingTop: 5, paddingBottom: 5 }}
                    onClick={() => bridge()?.ToggleMute()}
                >
                    <Text className="font-bold text-slate-100" style={{ fontSize: 10 }} text={state.muted ? "SFX OFF" : "SFX ON"} />
                </Button>

                {state.phase === "battle" && (
                    <Button
                        className="rounded-lg mr-1.5 items-center justify-center"
                        style={{ backgroundColor: "rgba(28,25,23,0.92)", borderWidth: 1, borderColor: "#dc2626", paddingLeft: 8, paddingRight: 8, paddingTop: 5, paddingBottom: 5 }}
                        onClick={() => bridge()?.RetreatToTown()}
                    >
                        <Text className="font-bold text-red-200" style={{ fontSize: 10 }} text="Retreat" />
                    </Button>
                )}

                <Button
                    className="rounded-lg items-center justify-center"
                    style={{ backgroundColor: "rgba(15,23,42,0.92)", borderWidth: 1, borderColor: "#f59e0b", paddingLeft: 8, paddingRight: 8, paddingTop: 5, paddingBottom: 5 }}
                    onClick={() => bridge()?.TogglePause()}
                >
                    <Text className="font-bold text-amber-300" style={{ fontSize: 10 }} text="Menu" />
                </Button>
            </View>
        </View>
    )
}
