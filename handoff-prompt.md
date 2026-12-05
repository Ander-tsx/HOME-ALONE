# Prompt para la nueva sesión (Windows 11)

Quiero crear un videojuego 3D tipo "Mi pobre angelito" (Home Alone) en Unity, y que trabajes sobre él vía Unity MCP. Todavía no hay proyecto creado: empieza desde cero.

## Concepto
Un niño se queda solo en una casa grande. Ladrones intentan entrar. El niño debe huir, esconderse y poner trampas. Objetivo visual: lo más realista que permitan Unity y los assets que consigamos (assets gratuitos de internet, animaciones de Mixamo o similares). Tú generas escenas, scripts, prefabs, materiales, iluminación, IA de ladrones, sistema de trampas, etc.

## Mi equipo (esta sesión corre aquí)
- Windows 11, Ryzen 7 5700G (GPU integrada Vega, SIN GPU dedicada), 32 GB RAM.
- SSD de 256 GB lento pero casi vacío. Evita guardar cachés innecesarias; el proyecto va en este SSD.
- Implicación: HDRP con ray tracing no es viable en la iGPU. Antes de crear nada, propónme el pipeline realista (URP de alta calidad con lightmaps horneados, SSAO, post-proceso, assets PBR / HDRP solo si añado GPU). Dame tu recomendación y espera mi OK.

## Qué quiero que hagas primero (en orden)
1. Verifica qué tengo instalado: Unity Hub, editor Unity 6 (en el Mac usaba 6000.6.4f1; instala la misma u otra Unity 6 LTS), módulo WebGL, `uv`/`uvx`, Python, git, git-lfs. Dime qué falta y guíame para instalarlo.
2. Crea el proyecto Unity en una carpeta que acordemos, con `git init` y `.gitignore` de Unity.
3. Instala el paquete MCP for Unity en el proyecto. Añade a `Packages/manifest.json`:
   `"com.coplaydev.unity-mcp": "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main"`
4. Configura el servidor MCP en Claude. En mi Mac funciona así (stdio, adapta rutas a Windows):
   `uvx --from mcpforunityserver==10.3.0 mcp-for-unity --transport stdio`
   Alternativa HTTP que usé en otro proyecto: `http://127.0.0.1:8080/mcp`.
   Dime cuándo debo abrir el proyecto en Unity y activar el bridge (Window > MCP for Unity > Start), y confirma la conexión con `set_active_instance`.
5. Cuando yo confirme que Unity está abierto y conectado, empieza a construir: greybox de la casa, iluminación, jugador, ladrones con NavMesh, trampas, UI.

## Pregunta lateral: ¿jugable en navegador con GitHub Pages?
Respuesta preliminar (valídala): 
- HDRP NO soporta WebGL. Navegador implica URP, con límites fuertes de memoria, texturas y shaders.
- Unity 6 tiene soporte WebGPU experimental; WebGL2 es lo estable.
- GitHub Pages sirve archivos estáticos (límite ~1 GB por sitio, 100 MB por archivo, sin Git LFS). Los builds WebGL comprimidos (Brotli/Gzip) necesitan configurar encabezados; Pages no los sirve bien, hay que usar descompresión por fallback o build sin comprimir. itch.io es alternativa más cómoda.
- Un juego "hiperrealista" completo no cabe en WebGL. Opción realista: versión de escritorio hiperrealista + versión web recortada (demo de una habitación).
Dime qué ruta recomiendas y qué se pierde en cada una.

## Reglas
- Antes de descargar assets, dime nombre, fuente, tamaño y licencia, y espera mi OK.
- Revisa `read_console` tras cada script nuevo.
- Hablo español.
