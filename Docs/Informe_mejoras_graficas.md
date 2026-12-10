# Informe de mejoras gráficas

## Plataforma detectada

El proyecto entregado es Unity 6.0.7f1 con URP 17.7.0, no Godot 4. El nivel jugable principal identificado es `Assets/Scenes/Nivel0_Administracion.unity`. Conservé las escenas, modelos, texturas y lógica existentes.

## Cambios realizados

- `Assets/Generated/Level0_Admin/Level0_PostProcessProfile.asset`: el volumen global del nivel ya referenciaba este perfil, pero estaba vacío. Se completó con ACES, SSAO, bloom moderado y viñeta tenue usando componentes URP incluidos. La oclusión depende de la Renderer Feature SSAO existente en `PC_Renderer`.
- `Assets/Scenes/Nivel0_Administracion.unity`: se elevó suavemente la iluminación ambiental azul grisácea de cielo, horizonte y suelo para recuperar detalle en sombras sin añadir una luz omnipresente ni cambiar el nivel de intensidad ambiental que consultan los sistemas de juego.
- `Assets/Scripts/Rendering/GraphicsQualityProfiles.cs`: presets LOW, MEDIUM y HIGH invocables desde una pantalla de ajustes con `GraphicsQualityProfiles.Apply(...)`. El preset seleccionado se guarda con PlayerPrefs. Ajusta escala de renderizado, distancia/resolución de sombras y sombras de luces adicionales, conservando el renderer diferido actual.

## Estado gráfico verificado por inspección de archivos

- El nivel ya contiene luces puntuales con sombras, una luz de acento y un volumen global.
- El sistema `PoweredLight` existente está integrado con dispositivos eléctricos; no se modificó la lógica de juego.
- URP PC ya usa renderer diferido, HDR, SSAO, reflexión de probes y four cascades. Las luces de escena mantienen sus sombras dinámicas.
- Los perfiles LOW/MEDIUM/HIGH están disponibles como API runtime y persisten entre sesiones; el proyecto no tiene una pantalla de ajustes gráficos conectada a esta API.

## Límites y pendientes

- URP 17.7.0 incluido no ofrece SSR ni niebla volumétrica integrados. No se añadieron paquetes o render features externos sin validar compatibilidad y coste.
- No se horneó iluminación ni se generaron lightmaps; las luces que cambian con la energía necesitan conservar respuesta directa dinámica.
- No se ejecutó Unity ni se hicieron capturas de las pruebas visuales: el informe no afirma que los resultados visuales o el rendimiento hayan sido validados en ejecución.
- Queda conectar `GraphicsQualityProfiles.Apply` a los controles de la pantalla de ajustes cuando esa interfaz esté disponible. El antialiasing sigue en 1x porque el renderer PC es diferido y URP no aplica MSAA en ese modo.
