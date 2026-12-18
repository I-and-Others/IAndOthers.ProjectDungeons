import { useEffect, useState } from "react"
import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { BattleState, GameSettings } from "../types"

const DISPLAY_MODES = ["Borderless", "Fullscreen", "Windowed"]
const MSAA_OPTIONS = [
    { val: 1, label: "Off" },
    { val: 2, label: "2x" },
    { val: 4, label: "4x" },
]
const SCALE_OPTIONS = [
    { val: 0.75, label: "75%" },
    { val: 1.0, label: "100%" },
    { val: 1.25, label: "125%" },
]

export function PauseSettingsModal({ state }: { state: BattleState }) {
    const [cfg, setCfg] = useState<GameSettings>({
        sfxVolume: 0.6,
        musicVolume: 0.28,
        muted: state.muted,
        qualityLevel: 1,
        qualityNames: ["Mobile", "PC"],
        fullscreen: true,
        resolutionIndex: 0,
        resolutionLabels: ["1920x1080", "1600x900", "1280x720"],
        displayMode: 0,
        msaaLevel: 4,
        renderScale: 1.0,
        vsync: true,
    })

    useEffect(() => {
        if (!state.paused) return
        const b = bridge()
        if (!b) return
        try {
            const parsed = JSON.parse(b.GetSettingsJson())
            setCfg((prev) => ({ ...prev, ...parsed }))
        } catch {
            // keep defaults
        }
    }, [state.paused])

    if (!state.paused) return null

    const apply = (next: GameSettings) => {
        setCfg(next)
        const b = bridge()
        if (!b) return
        if (typeof b.ApplyFullSettings === "function") {
            b.ApplyFullSettings(
                next.sfxVolume,
                next.musicVolume,
                next.muted,
                next.qualityLevel,
                next.resolutionIndex,
                next.displayMode,
                next.msaaLevel,
                next.renderScale,
                next.vsync
            )
        } else {
            b.ApplySettings(next.sfxVolume, next.musicVolume, next.muted, next.qualityLevel, next.resolutionIndex)
        }
    }

    const sfxPct = Math.round(cfg.sfxVolume * 100)
    const musicPct = Math.round(cfg.musicVolume * 100)
    const resLabels = cfg.resolutionLabels && cfg.resolutionLabels.length > 0 ? cfg.resolutionLabels : ["1920x1080", "1600x900", "1280x720"]
    const activeResLabel = resLabels[cfg.resolutionIndex] ?? resLabels[0]
    const brandLogo = icon("brand.logo")

    return (
        <View
            className="absolute inset-0 items-center justify-center"
            style={{ backgroundColor: "rgba(6, 9, 16, 0.85)" }}
        >
            <View
                className="bg-slate-900 border-2 border-amber-400 rounded-2xl p-5"
                style={{ width: 520, flexShrink: 0 }}
            >
                <View className="flex-row items-center justify-between pb-3 mb-3 border-b border-slate-700">
                    <View className="flex-row items-center">
                        {brandLogo && <Image sprite={brandLogo} style={{ width: 34, height: 34, marginRight: 8, flexShrink: 0 }} />}
                        <View>
                            <Text className="text-lg font-bold text-amber-300" text="TACTICAL MENU" />
                            <Text className="text-xs text-slate-400" text={`Round ${state.round} — Display, Graphics & Audio`} />
                        </View>
                    </View>
                    <Button
                        className="border border-amber-300 rounded-lg"
                        style={{ backgroundColor: "#d97706", paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6 }}
                        onClick={() => bridge()?.TogglePause()}
                    >
                        <Text className="text-xs font-bold text-slate-950" text="Resume [Esc]" />
                    </Button>
                </View>

                {/* Resolution Selector */}
                <View className="mb-3">
                    <View className="flex-row items-center justify-between mb-1">
                        <Text className="text-xs font-bold text-slate-200" text="Resolution" />
                        <Text className="text-xs font-bold text-amber-300" text={activeResLabel} />
                    </View>
                    <View className="flex-row items-center">
                        <Button
                            className="border border-slate-600 rounded-lg mr-2"
                            style={{ backgroundColor: "#1e293b", paddingLeft: 12, paddingRight: 12, paddingTop: 5, paddingBottom: 5 }}
                            onClick={() => apply({ ...cfg, resolutionIndex: (cfg.resolutionIndex - 1 + resLabels.length) % resLabels.length })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="◀" />
                        </Button>
                        <View className="flex-1 bg-slate-950 border border-slate-700 rounded-lg items-center justify-center mr-2" style={{ height: 28 }}>
                            <Text className="text-xs font-bold text-slate-100" text={activeResLabel} />
                        </View>
                        <Button
                            className="border border-slate-600 rounded-lg"
                            style={{ backgroundColor: "#1e293b", paddingLeft: 12, paddingRight: 12, paddingTop: 5, paddingBottom: 5 }}
                            onClick={() => apply({ ...cfg, resolutionIndex: (cfg.resolutionIndex + 1) % resLabels.length })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="▶" />
                        </Button>
                    </View>
                </View>

                {/* Display Mode */}
                <View className="mb-3">
                    <Text className="text-xs font-bold text-slate-200 mb-1" text="Display Mode" />
                    <View className="flex-row">
                        {DISPLAY_MODES.map((label, i) => {
                            const active = cfg.displayMode === i
                            return (
                                <Button
                                    key={label}
                                    className="flex-1 rounded-lg mr-1.5 items-center justify-center"
                                    style={{
                                        backgroundColor: active ? "#d97706" : "#0f172a",
                                        borderWidth: 1,
                                        borderColor: active ? "#fde68a" : "#334155",
                                        height: 28,
                                    }}
                                    onClick={() => apply({ ...cfg, displayMode: i, fullscreen: i !== 2 })}
                                >
                                    <Text className="text-xs font-bold" style={{ color: active ? "#0f172a" : "#cbd5e1" }} text={label} />
                                </Button>
                            )
                        })}
                    </View>
                </View>

                {/* Render Scale + MSAA */}
                <View className="flex-row mb-3">
                    <View className="flex-1 mr-2">
                        <Text className="text-xs font-bold text-slate-200 mb-1" text="Render Sharpness" />
                        <View className="flex-row">
                            {SCALE_OPTIONS.map((opt) => {
                                const active = Math.abs(cfg.renderScale - opt.val) < 0.05
                                return (
                                    <Button
                                        key={opt.label}
                                        className="flex-1 rounded-lg mr-1 items-center justify-center"
                                        style={{
                                            backgroundColor: active ? "#0284c7" : "#0f172a",
                                            borderWidth: 1,
                                            borderColor: active ? "#bae6fd" : "#334155",
                                            height: 26,
                                        }}
                                        onClick={() => apply({ ...cfg, renderScale: opt.val })}
                                    >
                                        <Text className="text-xs font-bold" style={{ color: active ? "#ffffff" : "#cbd5e1" }} text={opt.label} />
                                    </Button>
                                )
                            })}
                        </View>
                    </View>

                    <View className="flex-1">
                        <Text className="text-xs font-bold text-slate-200 mb-1" text="Anti-Aliasing" />
                        <View className="flex-row">
                            {MSAA_OPTIONS.map((opt) => {
                                const active = cfg.msaaLevel === opt.val
                                return (
                                    <Button
                                        key={opt.label}
                                        className="flex-1 rounded-lg mr-1 items-center justify-center"
                                        style={{
                                            backgroundColor: active ? "#0284c7" : "#0f172a",
                                            borderWidth: 1,
                                            borderColor: active ? "#bae6fd" : "#334155",
                                            height: 26,
                                        }}
                                        onClick={() => apply({ ...cfg, msaaLevel: opt.val })}
                                    >
                                        <Text className="text-xs font-bold" style={{ color: active ? "#ffffff" : "#cbd5e1" }} text={opt.label} />
                                    </Button>
                                )
                            })}
                        </View>
                    </View>
                </View>

                {/* VSync + Master Audio */}
                <View className="flex-row mb-3">
                    <View className="flex-1 flex-row items-center justify-between bg-slate-950 border border-slate-800 rounded-lg px-3 py-1.5 mr-2">
                        <Text className="text-xs font-bold text-slate-200" text="VSync" />
                        <Button
                            className="rounded px-2.5 py-0.5"
                            style={{ backgroundColor: cfg.vsync ? "#065f46" : "#1e293b", borderWidth: 1, borderColor: cfg.vsync ? "#34d399" : "#475569" }}
                            onClick={() => apply({ ...cfg, vsync: !cfg.vsync })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text={cfg.vsync ? "ON" : "OFF"} />
                        </Button>
                    </View>

                    <View className="flex-1 flex-row items-center justify-between bg-slate-950 border border-slate-800 rounded-lg px-3 py-1.5">
                        <Text className="text-xs font-bold text-slate-200" text="Master Audio" />
                        <Button
                            className="rounded px-2.5 py-0.5"
                            style={{ backgroundColor: cfg.muted ? "#7f1d1d" : "#065f46", borderWidth: 1, borderColor: cfg.muted ? "#f87171" : "#34d399" }}
                            onClick={() => apply({ ...cfg, muted: !cfg.muted })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text={cfg.muted ? "MUTED" : "ON"} />
                        </Button>
                    </View>
                </View>

                {/* SFX & Music Volumes */}
                <View className="flex-row mb-3">
                    <View className="flex-1 mr-2">
                        <View className="flex-row justify-between mb-1">
                            <Text className="text-xs font-bold text-slate-200" text="SFX Volume" />
                            <Text className="text-xs font-bold text-amber-300" text={`${sfxPct}%`} />
                        </View>
                        <View className="flex-row items-center">
                            <Button
                                className="bg-slate-800 border border-slate-600 rounded px-2 py-0.5 mr-1.5"
                                onClick={() => apply({ ...cfg, sfxVolume: Math.max(0, Math.round((cfg.sfxVolume - 0.1) * 10) / 10) })}
                            >
                                <Text className="text-xs font-bold text-slate-100" text="-" />
                            </Button>
                            <View className="flex-1 h-2 bg-slate-950 rounded overflow-hidden mr-1.5 border border-slate-700">
                                <View className="h-full bg-amber-400" style={{ width: `${sfxPct}%` }} />
                            </View>
                            <Button
                                className="bg-slate-800 border border-slate-600 rounded px-2 py-0.5"
                                onClick={() => apply({ ...cfg, sfxVolume: Math.min(1, Math.round((cfg.sfxVolume + 0.1) * 10) / 10) })}
                            >
                                <Text className="text-xs font-bold text-slate-100" text="+" />
                            </Button>
                        </View>
                    </View>

                    <View className="flex-1">
                        <View className="flex-row justify-between mb-1">
                            <Text className="text-xs font-bold text-slate-200" text="Music Volume" />
                            <Text className="text-xs font-bold text-sky-300" text={`${musicPct}%`} />
                        </View>
                        <View className="flex-row items-center">
                            <Button
                                className="bg-slate-800 border border-slate-600 rounded px-2 py-0.5 mr-1.5"
                                onClick={() => apply({ ...cfg, musicVolume: Math.max(0, Math.round((cfg.musicVolume - 0.05) * 20) / 20) })}
                            >
                                <Text className="text-xs font-bold text-slate-100" text="-" />
                            </Button>
                            <View className="flex-1 h-2 bg-slate-950 rounded overflow-hidden mr-1.5 border border-slate-700">
                                <View className="h-full bg-sky-400" style={{ width: `${musicPct}%` }} />
                            </View>
                            <Button
                                className="bg-slate-800 border border-slate-600 rounded px-2 py-0.5"
                                onClick={() => apply({ ...cfg, musicVolume: Math.min(1, Math.round((cfg.musicVolume + 0.05) * 20) / 20) })}
                            >
                                <Text className="text-xs font-bold text-slate-100" text="+" />
                            </Button>
                        </View>
                    </View>
                </View>

                {/* Navigation Actions */}
                <View className="flex-row pt-2 border-t border-slate-700 mb-2">
                    <Button
                        className="flex-1 bg-slate-800 border border-slate-600 rounded-lg py-2 mr-2 items-center"
                        onClick={() => bridge()?.RetreatToTown()}
                    >
                        <Text className="text-xs font-bold text-amber-200" text="Sanctuary" />
                    </Button>
                    <Button
                        className="flex-1 bg-slate-800 border border-slate-600 rounded-lg py-2 mr-2 items-center"
                        onClick={() => bridge()?.OpenMainMenu()}
                    >
                        <Text className="text-xs font-bold text-slate-200" text="Main Menu" />
                    </Button>
                    <Button
                        className="flex-1 bg-stone-900 border border-red-700/80 rounded-lg py-2 items-center"
                        onClick={() => bridge()?.QuitGame()}
                    >
                        <Text className="text-xs font-bold text-red-200" text="Quit" />
                    </Button>
                </View>

                <View className="bg-slate-950 border border-slate-800 rounded-lg px-3 py-1.5">
                    <Text className="text-slate-400" style={{ fontSize: 10 }} text="WASD/Arrows: Pan • Q/E or Right-Drag: Orbit • Scroll: Zoom • R: Reset • 1-6: Skill • Space: End Turn" />
                </View>
            </View>
        </View>
    )
}
