# Avisos de pedidos

Tres eventos generan avisos: al crear un pedido, `OrderPlaced` se encola para el teléfono privado de la tienda; al marcarlo listo, `OrderReady` se encola para el teléfono verificado del cliente; al cancelarlo desde cocina, `OrderCancelled` se encola para ese cliente. Aceptación, preparación, entrega y rechazo no generan otros SMS. Los PIN de verificación son independientes.

En Configuración → Avisos por SMS, el encargado guarda diez dígitos mexicanos; +52 aparece separado del input. Se acepta pegar el número con prefijo. Vacío desactiva avisos a cocina. El teléfono no se devuelve en las rutas públicas del catálogo. Las tiendas existentes comienzan sin teléfono configurado; no se asume ni reutiliza un número personal.

Las plantillas, incluida la del PIN, caben en un solo SMS (máximo 160 caracteres GSM-7, sin `á í ó ú`), es decir, un crédito de Altiria cada una. El SMS de cancelación remite a Mis pedidos para ver el motivo completo, sin incluir texto variable que altere la longitud. El envío se describe en el [README](../README.md).

La cancelación solo la ejecutan encargado o cocina de la tienda, con motivo obligatorio de hasta 500 caracteres, desde Pendiente, Aceptado o EnPreparacion. Listo, Entregado, Rechazado y NoRecogido no pueden cancelarse. Un pedido cancelado no puede reactivarse; repetir su cancelación es idempotente. Queda el actor y el motivo en el historial. No se habilita cancelación por parte del cliente.

El pedido y su aviso se guardan en la misma transacción. La clave de idempotencia del pedido y el índice único (OrderId, TemplateType) evitan avisos duplicados por repetición de la solicitud o del cambio de estado. El worker reintenta, hasta tres intentos, solo cuando es seguro que Altiria no aceptó el mensaje; en los demás casos lo marca `Failed`. Un fallo del proveedor no pierde el pedido. `Submitted` confirma aceptación por el proveedor, no entrega al celular.

Pruebas: integración SQL en Foodies_Tests para privacidad, permisos, validación, ausencia de teléfono, duplicados y destinatarios; el adaptador se prueba con un proveedor simulado en memoria. No se envían SMS reales. Falta comprobar la entrega al celular con Altiria.
