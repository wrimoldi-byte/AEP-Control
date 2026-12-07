## v2.36.2 — Gemini DOCS sin Tesseract en modo IA

El modo IA identifica filas por separadores horizontales, identifica las barras DOCS por coincidencia de píxeles y extrae únicamente los tres campos de código. No reconoce caracteres localmente. El Nbr parte de la primera fila completa indicada por el operador; el scroll requiere solapamiento visual exacto. No envía huellas locales ni capturas originales. Vista previa y autorización obligatorias; cancelar si algún recorte incluye información personal/confidencial. Las posiciones dudosas se dejan vacías, el destino se indica manualmente. Verificar Nbr y campos antes de consulta preventiva. Tesseract continúa únicamente en modo OCR local. Pendiente validación integral en Sabre.

## v2.36.1 — Captura experimental Gemini DOCS

Seleccionar IA Gemini y clic izquierdo en Leer documentación de PAX. Captura local con scroll (hasta 12 pantallas/80 filas por lote), identifica Nbr y aísla recortes de glifos de tipo/emisor/nacionalidad mediante Tesseract. No envía capturas originales; reconstruye una imagen con identificadores temporales, recortes y destino indicado. Revisión visual obligatoria de todos los recortes y autorización de empresa antes del envío. La anonimización automática no es garantía; si hay datos personales, cancelar. Filas sin recortes fiables quedan vacías. Control de solapamiento, total y continuidad; lotes parciales no son vuelos completos. Resultados editables y consulta de perfiles confirmados en Sabre, agrupados, con advertencias de vigencia, edad e itinerario. No autoriza embarque. Clic derecho conserva prueba ficticia, modo OCR local conserva flujo anterior. Pendiente validar con Sabre.

## v2.36.0 — Piloto Gemini Vision DOCS

Clic derecho en Leer documentación de PAX: genera una muestra ficticia con ocho filas o abre una imagen previamente anonimizada. Vista previa y confirmación explícita antes de transmitir a Gemini. No captura Sabre en esta modalidad. Devuelve solo fila, nacionalidad, emisor, tipo y destino; comprueba ocho filas ficticias contra valores esperados. No se integra con la consulta de visas ni autoriza embarque. El OCR local anterior queda disponible mediante clic izquierdo. No enviar capturas reales a la API gratuita; la lectura automática real necesita autorización y tratamiento de datos apropiado. La prueba de API requiere clave y conexión del usuario.

## v2.35.5 — OCR por línea DOCS y confirmación manual

- Los bloques dudosos se separan en líneas horizontales de texto; Tesseract lee cada DOCS por separado. Una nacionalidad delimitada puede conservarse como candidata aunque el emisor, tipo o fechas sean ilegibles. No se adivinan tipos ni emisores y no se reemplaza una lectura contradictoria. Las candidatas requieren verificación manual.
- Botón Verificar / corregir DOCS para completar los campos migratorios de una fila comparándolos con Sabre. No altera el Excel de lecturas originales. Consulta orientativa solamente; validar Timatic e itinerario completo. Pendiente comprobar precisión y velocidad en Sabre real.

## v2.35.4 — Reintento de bloques dudosos

- Conserva los bloques físicos. Relee a 4x y 5x los bloques con DOCS incompletos o tipo ilegible. Solo sustituye una lectura si las variantes concuerdan en los datos del documento, fila, nacionalidad y tipo recuperado. No suma resultados ni deduce el tipo documental por nacionalidad. Si no hay acuerdo conserva el estado de revisión. La precisión en Sabre y el rendimiento aún deben verificarse.

## v2.35.3 — OCR DOCS por bloques físicos

- Detecta separadores horizontales de Sabre, amplía cada bloque por separado y aplica contraste según el histograma. Los bloques no comparten su encabezado; números de fila duplicados en una misma pantalla o fuera de secuencia quedan sin asociación. No mezcla OCR de otros motores.
- Requiere seleccionar desde Nbr hasta las líneas DOCS completas, incluyendo bordes horizontales. Los bloques cortados se omiten; la cobertura real debe verificarse. Ante falta de solapamiento o baja cobertura detiene el scroll. No autoriza embarque; comprobar documentos e itinerario en Sabre y Timatic.

## v2.35.2 — DOCS enfocado en nacionalidad

- Seleccionar mitad izquierda de la tabla Sabre y confirmar manualmente el IATA del tramo. El código no representa el itinerario completo. Un destino OCR incompatible bloquea la consulta.
- Reconoce nacionalidad aunque el tipo documental sea ilegible, sin inferirlo. Asociación solo por apellido y fila, campos dudosos en revisión. Mantiene un único motor por recorrido. No autoriza embarque; comprobar todos los datos en Sabre y Timatic. Validación en Sabre pendiente.

## v2.35.1 — DOCS lectura conservadora

- Un solo OCR por recorrido (Tesseract si está disponible, Windows en caso contrario), sin sumar interpretaciones parciales. Estructura explícita de DOCS y asociación de destino/fila solo si coincide el primer apellido. No descarta documentos completos sin asociación: los deja pendientes, sin consulta migratoria ni exportación.
- Deduplicación por tipo, emisor y número; discrepancias bloqueadas. No garantiza que números OCR diferentes correspondan a personas distintas, ni cobertura total. Detiene la captura ante cobertura baja. Revisar todas las filas en Sabre y validar Timatic.

## v2.35.0 — Tesseract OCR local experimental para DOCS

- Tesseract se prueba primero a escala 3x, con recorte alternativo y Windows OCR de respaldo. No envía capturas ni textos DOCS fuera del equipo. El diagnóstico diferencia motores.
- Distribución ZIP: extraer **todos** los archivos juntos, incluidos `x64`, `tessdata` y DLL de runtime. No copiar solamente el EXE. La compilación valida el ejecutable publicado con una captura sintética. Las capturas reales no se guardan ni se suben al repositorio.
- No garantiza lectura completa: usar prueba de una pantalla, revisar discrepancias, validar documentos y Timatic. Si falla Tesseract, Windows OCR permanece disponible.

## v2.34.3 — Recuperación de nacionalidad de DOCS parcial

- Si faltan barras OCR, recupera únicamente una nacionalidad reconocible inmediatamente antes de una fecha de nacimiento y después de un número documental plausible. No inventa números de documento; toda recuperación parcial queda en revisión manual y se excluye del Excel documental. Los campos dudosos no autorizan consultas concluyentes.
- Diagnóstico ampliado con cantidad de caracteres, barras y líneas numéricas, sin texto identificatorio. Pruebas sintéticas para separadores perdidos. Pendiente prueba en Sabre real.

## v2.34.2 — OCR DOCS por zonas y líneas

- Lectura local de pantalla completa, recorte izquierdo ampliado y bandas horizontales separadas cuando faltan documentos. Admite separadores OCR perdidos si la estructura sigue siendo inequívoca; no infiere tipo I de 1/L.
- Modo prueba de una pantalla; si la cobertura inicial es insuficiente, detiene el scroll para corregir el recorte. Las filas visibles sin DOCS aparecen como revisión, no se ocultan. Copia de diagnóstico numérico sin datos personales. No se certifica que todas las filas ni todos los destinos se hayan leído.

## v2.34.1 — Corrección OCR DOCS

- Acepta fechas Sabre con año de dos o cuatro dígitos y espacios OCR. Si la fecha no puede interpretarse, conserva la nacionalidad y marca revisión. No inventa fechas ambiguas de nacimiento.
- OCR alternativo local cuando la reconstrucción por filas omite documentos. Conserva registros parciales e informa destinos ilegibles. Verificar cobertura en Sabre.
- Se actualiza el título con la versión real del ejecutable.

## v2.34.0 — DOCS: filtro preventivo de visa (experimental)

- Abrir DOCS/OB desde el inicio y marcar todas las columnas hasta Dest/C y las líneas DOCS completas. Configurar la rueda Windows a 1–3 líneas; captura automática local con solapamiento, Escape detiene. Verificar que llegó al final y que no faltan filas ni infantes. Los avisos de cobertura no garantizan lectura completa.
- Se toma nacionalidad del cuarto campo DOCS, no del emisor. Se conservan líneas de adulto e infante y se agrupan consultas por nacionalidad/emisor/tipo/destino visible/grupo etario/fecha. Dest no prueba itinerario completo.
- Confirmar fecha y pulsar Consultar visa; requiere Gemini configurado y disponibilidad de Google Search en el modelo/proyecto. No envía imágenes, nombres, números de documento ni fechas de nacimiento. Puede no estar disponible en el plan gratuito; comprobar costos. La caché en memoria dura durante la ventana y solo para consultas con fuentes en el mismo día.
- Los resultados son indicios, no autorización de embarque. Abrir detalle con doble clic, verificar autoridad y vigencia de las fuentes y revisar Timatic, ruta completa, residencia, motivo, visados y excepciones. Sin fuentes verificables o ante errores, Revisar. El Excel conserva el formato documental anterior, sin conclusiones de visa.
- No hay conexión Timatic ni base de datos oficial persistente. No se certifica cobertura OCR ni reglas migratorias de forma automática.

## v2.33.2 — Corrección de CDC BKUP en Sabre

- Reconoce numeración de fila confundida por OCR (`9` como `S`): ya no pierde a un pasajero cuyo número de fila fue leído como S.
- Conserva segundos nombres, consolida capturas solapadas y recupera un asiento válido en una pantalla posterior.
- Valida el asiento cuando está junto a la clase (`Y-A 22A`, `Y-S 30J`); si el OCR solo ve `1B` cerca del equipaje, deja el asiento vacío para revisión en lugar de atribuirlo erróneamente.
- Pruebas de regresión con nombres ficticios y el formato de Sabre: 4 pasajeros, 4 BKUP.
- La presencia de BKUP no reemplaza la revisión documental CDC.

## v2.33.1 — Corrección de scroll de Gemini en EDITS

- La captura IA de EDITS intenta enfocar Sabre y mover la rueda con entrada nativa; si no detecta cambios, prueba mensajes de scroll dirigidos al control.
- Si Sabre no se desplaza, cambia a **captura manual asistida** y avisa. No envía a Gemini una única pantalla como si fuera la lista entera sin que el operador confirme.
- Conserva el límite de 12 pantallas, los solapamientos, la deduplicación y la revisión de capturas. No altera el escaneo CDC, que sigue siendo manual.

## v2.32.0 — CDC EE.UU.: búsqueda de EDITS BKUP

- Nuevo botón **CDC EE.UU. · BKUP**, independiente del recuento de especiales.
- Para usarlo: abrir en Sabre la lista de EDITS correspondiente a pasajeros con destino o conexión en EE.UU., ubicar el inicio de la lista, pulsar el botón y seleccionar el área que incluye nombres y códigos.
- El programa captura localmente y hace scroll por Sabre, con solapamiento entre capturas. Hasta 12 pantallas por lote; si alcanza el límite, avisa que el resultado es parcial para continuar desde donde quedó.
- OCR local detecta **BKUP**, informa posibles lecturas dudosas **8KUP**, y elimina duplicados solamente cuando el nombre del pasajero es legible en la misma fila. Las líneas sin identidad se conservan para revisión, sin contarlas como pasajeros únicos.
- La vista de resultados permite marcar manualmente la columna **Declaración CDC revisada** y copiar el reporte. No se transmite información de pasajeros a Gemini.
- **Importante:** BKUP es un edit de Sabre, no prueba por sí mismo que el pasajero haya presentado una declaración válida. La ausencia de un BKUP en una lista de EDITS tampoco prueba falta de declaración. El CDC requiere que la aerolínea confirme la declaración firmada de cada pasajero que embarca hacia EE.UU., incluidos los tránsitos por EE.UU. El operador debe comprobarla mediante el procedimiento vigente de LATAM.

## v2.31.0 — Unir capturas antes de Gemini

Las capturas EDITS se alinean por coincidencia de píxeles en franjas con texto. Se recortan los solapamientos inequívocos y se concatenan a resolución original, en imágenes de hasta 2400 píxeles de alto (una captura original mayor se conserva intacta). No se borran pasajeros por similitud de nombres. Las coincidencias dudosas permanecen en imágenes separadas. La vista previa permite desplazarse por la imagen a tamaño real y muestra cuántas capturas se unieron. No se garantiza una única imagen ni una reducción fija de tiempo en Gemini.

## v2.30.0 — Menos capturas de EDITS

Ajustado para la lista de aproximadamente 9 pasajeros visibles: avanza 6 líneas según la configuración de rueda de Windows (dos pasos con la configuración habitual de 3 líneas). El margen esperado es de 3 pasajeros entre imágenes. La espera mínima baja de 1,05 s a 0,55 s, manteniendo dos comprobaciones consecutivas de estabilidad y esperando más si sigue moviéndose. Con Windows en 3 líneas, se espera aproximadamente la mitad de capturas en listas largas respecto de v2.29.0.

La cantidad real de pasajeros desplazados depende de Sabre y la altura de las filas. Seleccioná toda la lista visible y comprobá el solapamiento en la vista previa, especialmente si cambiás el tamaño de ventana. Se conservan los límites de lote y la edición libre.

## v2.29.0 — EDITS libre con doble clic

Doble clic sobre EDITS para escribir cualquier texto, código o aclaración. Enter o Tab guarda y Esc cancela. Se eliminó el botón Editar. El texto se conserva al exportar y queda protegido frente a OCR/IA. Si no tiene formato de cantidades, las columnas numéricas INF/ETO se exportan sin un total calculado. Permitir releer habilita su reemplazo por una nueva lectura.

## v2.28.0 — Captura EDITS sin saltos grandes

- Se captura tras cada paso de rueda; antes se enviaban cinco juntos.
- Se espera a que la imagen se estabilice antes de guardar y se detectan cambios pequeños de texto.
- Se detiene el desplazamiento al alcanzar el límite de pantallas, bytes o píxeles y se informa que la lectura es parcial.
- Windows debe tener la rueda configurada en 1 a 3 líneas por paso. Seleccioná la lista completa visible, incluyendo la numeración, y empezá desde arriba.
- Revisá que las capturas compartan filas y no falten números. Si se llena el lote, continuá desde donde quedó Sabre con otro lote del mismo vuelo. La continuidad numérica todavía no se valida automáticamente.

# AEP Control v2.27.0

Prototipo portátil para Windows que lee por OCR la tabla de vuelos del siguiente turno.

## Primera función

1. Abrir `AEPControl.exe`.
2. Presionar **Capturar tabla de vuelos**.
3. Marcar con el mouse solamente la tabla de Sabre.
4. Revisar los datos detectados: vuelo, destino, hora, equipo, Premium, Economy y total.

El OCR se procesa localmente con el motor de Windows. No se conecta a Sabre ni envía información a internet.

## Descargar el EXE

Entrar en **Actions**, abrir la ejecución más reciente y descargar el artefacto **AEP-Control-v2.27.0-win-x64**.

## Requisitos

- Windows 10 u 11 de 64 bits.
- Algún idioma de reconocimiento óptico instalado en Windows.

Esta versión es una prueba inicial. El resultado debe revisarse antes de utilizarlo operativamente.

## Cambios de v2.24

- **Configuración** ahora se abre siempre delante de la aplicación y bloquea correctamente la ventana principal hasta guardar o cancelar.
- Se pueden agregar, quitar y guardar más códigos EDITS desde el cuadro de configuración.
- Nueva cabecera profesional con agua y un avión LATAM, integrada dentro del ejecutable.
- Nueva paleta operativa azul, botones uniformes, filas alternadas y selección destacada sin reducir la legibilidad.

## Cambios de v2.23

- Se reforzó la lectura de **Origen** en llegadas y **Destino** en salidas.
- Cada captura se procesa dos veces y los resultados se fusionan por número de vuelo.
- Los códigos IATA se validan y se corrigen confusiones frecuentes como `G1G/GIG`, `L1M/LIM` y `P0A/POA`.
- Durante la lectura continua se elige el aeropuerto más reconocido, evitando que un error aislado quede guardado.

## Cambios de v2.22

- El botón **Leer datos de salida** ahora se llama **INFO DE ITO**.
- La pantalla ITO se procesa completa y también por sectores separados para mejorar la lectura de datos pequeños y de distintos colores.
- Se comparan múltiples resultados OCR antes de elegir matrícula, configuración y servicios.
- Se reforzó la corrección de confusiones habituales del OCR como `I/1`, `O/0` y `B/8`.
- Si el número de vuelo no se reconoce correctamente, se utiliza la salida seleccionada en la grilla en lugar de perder la captura.

## Funciones incorporadas en v2.21

- Nuevo botón **Leer datos de salida**: captura el cuadro operativo y lo relaciona con el vuelo por número.
- El OCR extrae **matrícula**, **configuración de aeronave** y los servicios `HLDL`, `HLDR`, `SPMLJ` y `SPMLY`.
- Los datos se exportan en las columnas **MATRÍCULA**, **CONF** y **SVCS** de la misma fila de salida.
- Los servicios con valor cero no recargan la planilla; si todos están en cero se informa `SIN SERVICIOS`.

## Mejoras conservadas de v2.20

- El Excel conserva PAX como `PE/Economy` (por ejemplo `7/14`) y ya no suma ambas cabinas.
- La lectura continua de EDITS reconoce `INF` y `ETO` y los exporta en sus columnas dedicadas.
- El Excel usa un formato operativo profesional con bloques separados de arribos y salidas, encabezados jerarquizados, filas alternadas, ETD destacado y panel congelado.

## v2.25: captura IA y edición manual

- Selector **OCR local (Windows) / IA Gemini (captura)**. El modo local sigue funcionando sin conexión.
- En IA, **Leer llegadas**, **Leer salidas**, **INFO DE ITO** y **Leer EDITS** capturan directamente una imagen y la envían a Gemini. No pasa por OCR de Windows. Documentación PAX conserva exclusivamente su lectura local.
- Una consulta por clic. Para listas largas, capturar cada página quieta. Los vuelos se fusionan y EDITS se acumula por identidad visible del pasajero; repetir una misma fila identificada no suma dos veces. Identidades mal leídas aún requieren revisión.
- Revisar el recorte antes de enviarlo y la respuesta antes de cargarla. Los campos ilegibles quedan vacíos y se presentan advertencias.
- **Configurar IA**: ingresar clave propia de Google AI Studio y modelo con visión. La clave se cifra con DPAPI del usuario Windows y no se incluye en código ni en el EXE.
- Usar un proyecto de Google **sin facturación habilitada**. La aplicación no puede verificar ese estado ni garantizar que el proveedor mantenga una cuota gratuita. No habilita facturación, cambia modelos o reintenta consultas automáticamente. HTTP 429 detiene la consulta. Límite local configurable, 100 solicitudes diarias por defecto (también cuentan intentos fallidos).
- Google puede utilizar contenido del nivel gratuito para mejorar productos. No enviar datos personales, sensibles o confidenciales. Probar con capturas ficticias o anonimizadas; verificar la política de la empresa antes de usar imágenes operativas. No se envía nada al ejecutar pruebas automáticas.
- **Doble clic o F2** en una celda permite corregirla directamente en la tabla, sin otra ventana. **Enter**, **Tab** o cambiar de celda guarda; **Esc** cancela. Se pueden corregir vuelo, aeropuerto, hora, equipo, PE/ECO, datos ITO de salidas y EDITS. Separar códigos con punto y coma: `WCHR 2; INF 1; ETO 3`. Borrar un código lo quita; borrar todo elimina las cantidades. Para confirmar cero en EDITS aún no leídos, escribir `WCHR 0`. Los errores se indican en la celda y en el estado, sin ventanas emergentes.
- Campos modificados se marcan **Manual**, se conservan frente a nuevas capturas locales o IA y se exportan al Excel, incluyendo INF/ETO en columnas propias. **Permitir releer** desprotege los campos y reinicia la acumulación IA de EDITS, sin borrar los valores actuales hasta una lectura nueva.
- La regla WCHC > WCHS > WCHR solo se aplica al mismo pasajero en capturas IA. Pasajeros distintos se cuentan por separado.
- Los datos del turno y sus protecciones permanecen en memoria durante la sesión; Reiniciar o cerrar limpia el turno. Exportar Excel antes de cerrar.

### Verificación

`dotnet run --project Tests/Tests.csproj --configuration Release` (Windows y .NET 8).
Pruebas de respuestas estructuradas, 3/5 sin reemplazos arbitrarios, deduplicación, prioridad de sillas por pasajero, edición real WinForms, protección de correcciones, DPAPI, solicitudes simuladas, errores de cuota y exportación XLSX. La lectura real necesita una clave propia y capturas de prueba; no se garantiza exactitud del modelo.

## v2.25.1

Configuración IA, editor y revisión de capturas se abren delante de la ventana principal. Configurar IA muestra instrucciones de clave, modelo y límite. El enlace a Google AI Studio minimiza el diálogo para dejar trabajar en el navegador; volver a la configuración desde la barra de tareas después de copiar la clave.

## v2.25.2

Refuerza las instrucciones de lectura de la hora por fila y movimiento. Normaliza horas H:mm, HHmm, HH:mm:ss, AM/PM y fechas seguidas de hora a HH:mm. Cada hora ilegible, ausente o inválida genera una advertencia por vuelo antes de cargar. No inventa horarios ni convierte zonas horarias.

## v2.26.0

Edición directa en las tablas de llegadas y salidas. Los cambios confirmados actualizan el mismo vuelo y el Excel; no se abre el editor aparte. Las correcciones conservan su protección ante OCR/IA. Revisión es una columna informativa. Las columnas tienen un ancho mínimo legible y desplazamiento horizontal.

## v2.27.0: scroll de EDITS con IA

1. Seleccioná **IA Gemini** y el vuelo. Abrí su lista de EDITS en Sabre y tocá **Leer EDITS**.
2. Marcá la zona de la lista una vez. La primera pantalla queda guardada localmente.
3. Hacé scroll en Sabre con pausas de un segundo. Conservá unas dos filas de solapamiento para no saltar pasajeros. El contador confirma las pantallas capturadas. También podés tocar **Capturar ahora**.
4. La ventana flotante no bloquea Sabre. Si tapa el recorte, arrastrala desde el título fuera de la zona; mientras se superponen, la captura se pausa.
5. Tocá **Terminar y revisar**, recorré las imágenes con **Anterior/Siguiente** y enviá el lote. Todas las imágenes van en una consulta. Revisá la respuesta antes de cargar los datos.

No se envían imágenes durante el scroll. Cancelar o cerrar la ventana flotante descarta ese lote sin modificar los datos ni consumir una consulta. Las imágenes se mantienen solo en memoria y se liberan al terminar. Las capturas idénticas se omiten; las filas solapadas se acumulan por identidad de pasajero, conservando la prioridad de sillas para la misma persona. La interpretación por IA puede requerir corrección.

Cada lote admite hasta 12 pantallas, 12 MB de PNG y 24 millones de píxeles. Al llenarse se avisa: cargá el lote y continuá desde la pantalla pendiente para el mismo vuelo. No mezcles vuelos ni corrijas manualmente los EDITS hasta terminar todos los lotes. La captura no implica que la lista esté completa; revisá el total al finalizar. Vuelos e ITO conservan su captura individual.
