import { oneJSConfig } from "onejs-unity/esbuild"

export default oneJSConfig({
    entry: "index.tsx",
    tailwind: { preflight: true },
    plugins: [],
})
