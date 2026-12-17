import { useEffect, useState } from "react"
import { View, Text, Button } from "onejs-react"
import { bridge } from "../bridge"
import type { GameSettings } from "../types"

const RES_LABELS = ["Fullscreen", "Window 1080p", "Window 720p"]

export function SettingsModal({ onClose }: { onClose: () => void }) {
    const [cfg, setCfg] = useState<GameSettings>({
        sfxVolume: 0.6,
        musicVolume: 0.28,
        muted: false,
        qualityLevel: 1,
        qualityNames: ["Low", "High"],
        fullscreen: true,
        resolutionIndex: 0,
    })

    useEffect(() => {
        const b = bridge()
        if (!b) return
        try {
            setCfg(JSON.parse(b.GetSettingsJson()))
        } catch {
            // keep defaults
        }
    }, [])

    const apply = (next: GameSettings) => {
        setCfg(next)
        bridge()?.ApplySettings(next.sfxVolume, next.musicVolume, next.muted, next.qualityLevel, next.resolutionIndex)
    }

    const sfxPct = Math.round(cfg.sfxVolume * 100)
    const musicPct = Math.round(cfg.musicVolume * 100)

    return (
        <View className="absolute inset-0 bg-slate-950/85 items-center justify-center">
            <View className="w-96 bg-slate-900 border-2 border-amber-400 rounded-2xl p-5">
                <View className="flex-row items-center justify-between pb-3 mb-3 border-b border-slate-700">
                    <Text className="text-lg font-bold text-amber-300" text="SETTINGS" />
                    <Button className="bg-slate-800 border border-slate-600 rounded-lg px-3 py-1" onClick={onClose}>
                        <Text className="text-xs font-bold text-slate-200" text="Close" />
                    </Button>
                </View>

                {/* SFX Volume */}
                <View className="mb-3">
                    <View className="flex-row items-center justify-between mb-1">
                        <Text className="text-xs font-bold text-slate-200" text="SFX Volume" />
                        <Text className="text-xs font-bold text-amber-300" text={`${sfxPct}%`} />
                    </View>
                    <View className="flex-row items-center">
                        <Button
                            className="bg-slate-800 border border-slate-600 rounded px-2.5 py-1 mr-2"
                            onClick={() => apply({ ...cfg, sfxVolume: Math.max(0, Math.round((cfg.sfxVolume - 0.1) * 10) / 10) })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="-" />
                        </Button>
                        <View className="flex-1 h-2.5 bg-slate-950 rounded overflow-hidden mr-2 border border-slate-700">
                            <View className="h-full bg-amber-400" style={{ width: `${sfxPct}%` }} />
                        </View>
                        <Button
                            className="bg-slate-800 border border-slate-600 rounded px-2.5 py-1"
                            onClick={() => apply({ ...cfg, sfxVolume: Math.min(1, Math.round((cfg.sfxVolume + 0.1) * 10) / 10) })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="+" />
                        </Button>
                    </View>
                </View>

                {/* Music Volume */}
                <View className="mb-3">
                    <View className="flex-row items-center justify-between mb-1">
                        <Text className="text-xs font-bold text-slate-200" text="Music Volume" />
                        <Text className="text-xs font-bold text-sky-300" text={`${musicPct}%`} />
                    </View>
                    <View className="flex-row items-center">
                        <Button
                            className="bg-slate-800 border border-slate-600 rounded px-2.5 py-1 mr-2"
                            onClick={() => apply({ ...cfg, musicVolume: Math.max(0, Math.round((cfg.musicVolume - 0.05) * 20) / 20) })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="-" />
                        </Button>
                        <View className="flex-1 h-2.5 bg-slate-950 rounded overflow-hidden mr-2 border border-slate-700">
                            <View className="h-full bg-sky-400" style={{ width: `${musicPct}%` }} />
                        </View>
                        <Button
                            className="bg-slate-800 border border-slate-600 rounded px-2.5 py-1"
                            onClick={() => apply({ ...cfg, musicVolume: Math.min(1, Math.round((cfg.musicVolume + 0.05) * 20) / 20) })}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="+" />
                        </Button>
                    </View>
                </View>

                {/* Mute Toggle */}
                <View className="flex-row items-center justify-between mb-3">
                    <Text className="text-xs font-bold text-slate-200" text="Master Audio" />
                    <Button
                        className={`rounded-lg px-3 py-1 border ${cfg.muted ? "bg-red-950 border-red-500" : "bg-emerald-950 border-emerald-400"}`}
                        onClick={() => apply({ ...cfg, muted: !cfg.muted })}
                    >
                        <Text className={`text-xs font-bold ${cfg.muted ? "text-red-200" : "text-emerald-200"}`} text={cfg.muted ? "MUTED" : "ENABLED"} />
                    </Button>
                </View>

                {/* Graphics Quality */}
                <View className="mb-3">
                    <Text className="text-xs font-bold text-slate-200 mb-1.5" text="Graphics Quality" />
                    <View className="flex-row">
                        {(cfg.qualityNames && cfg.qualityNames.length > 0 ? cfg.qualityNames : ["Low", "High"]).map((qName, i) => {
                            const active = cfg.qualityLevel === i
                            return (
                                <Button
                                    key={qName}
                                    className={`flex-1 rounded-lg py-1.5 mr-1.5 border ${active ? "bg-amber-600 border-amber-300" : "bg-slate-950 border-slate-700"}`}
                                    onClick={() => apply({ ...cfg, qualityLevel: i })}
                                >
                                    <Text className={`text-xs font-bold ${active ? "text-slate-950" : "text-slate-300"}`} text={qName} />
                                </Button>
                            )
                        })}
                    </View>
                </View>

                {/* Display Mode */}
                <View className="mb-3">
                    <Text className="text-xs font-bold text-slate-200 mb-1.5" text="Display Mode" />
                    <View className="flex-row">
                        {RES_LABELS.map((label, i) => {
                            const active = cfg.resolutionIndex === i
                            return (
                                <Button
                                    key={label}
                                    className={`flex-1 rounded-lg py-1.5 mr-1.5 border ${active ? "bg-amber-600 border-amber-300" : "bg-slate-950 border-slate-700"}`}
                                    onClick={() => apply({ ...cfg, resolutionIndex: i, fullscreen: i === 0 })}
                                >
                                    <Text className={`text-xs font-bold ${active ? "text-slate-950" : "text-slate-300"}`} text={label} />
                                </Button>
                            )
                        })}
                    </View>
                </View>

                {/* Controls Reference */}
                <View className="bg-slate-950/90 border border-slate-800 rounded-xl p-2.5 mt-1">
                    <Text className="text-xs font-bold text-amber-300 mb-1" text="CONTROLS" />
                    <Text className="text-xs text-slate-400" text="WASD: Pan Camera | Scroll: Zoom | Click Hex: Move / Target" />
                    <Text className="text-xs text-slate-400" text="1-6: Select Skill | Space: End Turn | Esc: Cancel / Menu" />
                </View>
            </View>
        </View>
    )
}
