# Elsebasbro Network

Envía archivos entre equipos con **Windows 11 de 64 bits** en una red local privada. Cada persona elige qué comparte y con quién. El equipo principal puede revisar las entregas una por una o recibirlas automáticamente de equipos vinculados.

[**Descargar el EXE portátil**](https://github.com/elsebasbro/elsebasbro-network/releases/download/v1.0.0/Elsebasbro-Network-1.0-Windows-x64.exe) · [Paquete completo en ZIP](https://github.com/elsebasbro/elsebasbro-network/releases/download/v1.0.0/Elsebasbro-Network-1.0-Windows-x64.zip) · [Código fuente](fuente/) · [Guía de uso](LEEME.txt)

**Versión 1.0 · Piloto** &nbsp;|&nbsp; Windows x64 · .NET Framework 4.8 · Wi-Fi o Ethernet

![Panel de control de Elsebasbro Network con datos de ejemplo](Vistas/Inicio.png)

## Conecta dos equipos por primera vez

1. **En ambos PC**, guarda el mismo EXE en una carpeta local estable. Ábrelo con tu usuario habitual y selecciona la IPv4 de la red privada que comparten.
2. **En el PC que recibe**, elige **Equipo principal** y **Manual**. En **Dispositivos → Crear código**, genera un código de un solo uso. Dura cinco minutos.
3. **En el otro PC**, elige **Usuario** y abre **Dispositivos → Vincular**. Si el principal no aparece, usa **Vincular por IP**. Compara la huella del principal antes de escribir el código.
4. **En el principal**, entra en **Recibir → Revisar**. Acepta la vinculación solo si la huella coincide con la del otro PC.
5. **Prueba el envío** con un documento pequeño. En **Compartir**, elige el archivo y el destinatario, revisa el envío y confirma. En el principal, acepta la entrega y comprueba el archivo en **Recibir**.

## Elige cómo compartir

| Si quieres… | Usa esta opción |
| --- | --- |
| Entregar una copia a uno o varios equipos | **Compartir → Revisar envío**. El original permanece en tu PC. |
| Ofrecer una carpeta para que otros la descarguen | **Publicar**. Elige quién puede descargarla y hasta cuándo. Mantén la aplicación abierta. |
| Acceder desde el Explorador de Windows | **Carpetas SMB**. Configura los permisos de la cuenta de Windows por separado. |
| Revisar transferencias y fallos | **Monitoreo** muestra la actividad que pasa por tu PC. Consulta **Diagnóstico** si falla la conexión. |

[Ver dispositivos](Vistas/Dispositivos.png) · [Compartir](Vistas/Compartir.png) · [Recibir](Vistas/Recibir.png) · [Monitoreo](Vistas/Monitoreo.png) · [Todas las capturas](Vistas/)

## Antes de ampliar la red

El ejecutable se distribuye sin firma digital. Mantén las protecciones de Windows activas. Usa una red privada de confianza y conserva una copia de tus archivos. Las transferencias directas usan TCP 47731 y los anuncios usan UDP 47732. No hace falta abrir puertos en el router. Consulta la [guía completa](LEEME.txt) para configurar la recepción automática, las reglas locales y los permisos SMB.

El [informe de pruebas](PRUEBAS.txt) documenta 46 comprobaciones con Mono en Linux, incluida una simulación de 20 instancias. La validación con equipos físicos Windows sigue pendiente. Empieza con dos PC y archivos de prueba.

## Compilar desde el código fuente

1. Descarga el repositorio desde **Code → Download ZIP** y extrae su contenido.
2. En Windows x64 con .NET Framework 4.8 y su compilador de C#, abre [fuente/Compilar.cmd](fuente/Compilar.cmd).
3. El ejecutable se genera en la carpeta `fuente`. Las [pruebas locales](fuente/tests/) incluyen el script para Mono y los ensayos de interfaz y transferencia.

## Licencia

Código abierto bajo la [licencia MIT](LICENSE).
