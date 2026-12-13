# abastecimiento-k8s

Actividad 3, Trabajo K8S. Diplomado en Arquitectura de Software, Universidad de La Sabana.

Autora: Aleida

Este repositorio tiene un microservicio pequeño, `abastecimiento-api`, y todo lo necesario para llevarlo desde un commit hasta Kubernetes sin pasos manuales: la imagen Docker, el chart de Helm con configuración por ambiente, las aplicaciones de ArgoCD y el pipeline de CI/CD en GitHub Actions.

El caso de negocio es sencillo a propósito. Las tiendas le piden mercancía al centro de distribución y el servicio registra y consulta esos pedidos de abastecimiento. Lo que interesa en esta actividad es cómo se empaqueta, se configura y se despliega.

## Arquitectura del flujo

```mermaid
flowchart LR
    dev[Desarrolladora] -->|git push a main| gh[(Repositorio GitHub)]
    gh -->|dispara| ci[GitHub Actions]
    ci -->|compila, construye, prueba<br/>y publica la imagen| hub[(Docker Hub)]
    ci -->|commit con la nueva versión<br/>en values-dev.yaml| gh
    argo[ArgoCD<br/>dentro del clúster] -->|vigila| gh
    argo -->|helm template + apply| k8s[Kubernetes<br/>namespace abastecimiento-dev]
    k8s -->|descarga la imagen| hub
```

El recorrido completo es este:

1. Hago push a `main` con un cambio en el código.
2. GitHub Actions compila el proyecto, construye la imagen, la prueba y la publica en Docker Hub con una versión nueva (`1.0.<número de ejecución>`).
3. El mismo pipeline escribe esa versión en `charts/abastecimiento/values-dev.yaml` y hace commit.
4. ArgoCD, que corre dentro del clúster, detecta que Git cambió y aplica el chart de Helm con la versión nueva.
5. Kubernetes reemplaza los pods uno por uno (rolling update) sin dejar el servicio abajo.

Un detalle importante: el pipeline nunca se conecta al clúster. Solo deja el cambio en Git y ArgoCD hace el resto desde adentro. Este modelo se llama GitOps y tiene dos ventajas: el clúster no tiene que estar expuesto a internet y Git queda como la única fuente de verdad de lo que está desplegado.

## Estructura del repositorio

```
abastecimiento-k8s/
├── src/Abastecimiento.Api/        Microservicio en .NET 8 (API mínima)
│   ├── Program.cs                 Endpoints y lectura de configuración
│   ├── Modelos/                   Pedido de abastecimiento
│   └── Datos/                     Repositorio en memoria
├── Dockerfile                     Imagen en dos etapas (compilar y ejecutar)
├── charts/abastecimiento/         Chart de Helm
│   ├── values.yaml                Valores por defecto
│   ├── values-dev.yaml            Override de desarrollo
│   ├── values-prod.yaml           Override de producción
│   └── templates/                 Deployment, Service, ConfigMap
├── argocd/
│   ├── app-dev.yaml               Aplicación de ArgoCD, sincronización automática
│   └── app-prod.yaml              Aplicación de ArgoCD, sincronización manual
└── .github/workflows/ci-cd.yaml   Pipeline de CI/CD
```

## El microservicio

API mínima en .NET 8. Los datos viven en memoria, lo cual alcanza para la actividad; en un caso real irían a una base de datos.

| Método | Ruta | Qué hace |
|---|---|---|
| GET | `/` | Versión desplegada, ambiente, mensaje y nombre del pod que respondió |
| GET | `/health` | Chequeo de salud que usa Kubernetes |
| GET | `/api/pedidos` | Lista los pedidos de abastecimiento |
| GET | `/api/pedidos/{id}` | Consulta un pedido |
| POST | `/api/pedidos` | Crea un pedido (tienda, SKU, descripción, cantidad) |

La aplicación no sabe en qué ambiente está hasta que se lo dicen. Lee `AMBIENTE`, `MENSAJE_BIENVENIDA` y `APP_VERSION` de variables de entorno, que llegan desde Helm. Por eso la misma imagen sirve para dev y prod.

## Docker

El `Dockerfile` tiene dos etapas. La primera usa la imagen del SDK de .NET para compilar y publicar. La segunda parte de la imagen `aspnet`, que solo trae el runtime, y copia lo publicado. La imagen final queda más liviana y no lleva código fuente ni herramientas de compilación.

Otras decisiones:

- Primero se copia el `.csproj` y se restauran dependencias, después el resto del código. Si solo cambia el código, Docker reutiliza la capa de dependencias.
- El contenedor corre con el usuario sin privilegios que trae la imagen oficial, no como root.
- Escucha en el puerto 8080.

## Helm: valores por defecto y overrides por ambiente

`values.yaml` tiene la configuración base. Cada ambiente tiene su archivo con lo que cambia, y Helm los combina: primero la base y encima el override.

| Valor | Base (`values.yaml`) | Dev | Prod |
|---|---|---|---|
| Réplicas | 1 | 1 | 3 |
| CPU / memoria solicitada | 50m / 64Mi | base | 100m / 128Mi |
| CPU / memoria límite | 250m / 256Mi | base | 500m / 512Mi |
| Nivel de logs | Information | Debug | Warning |
| Mensaje | genérico | "Ambiente de desarrollo..." | "Producción" |
| Versión de la imagen | 1.0.0 | la escribe el pipeline | se promueve a mano |

Las plantillas generan tres recursos:

- **ConfigMap** con la configuración de la aplicación.
- **Deployment** con la imagen, las réplicas, los chequeos de salud (`readinessProbe` y `livenessProbe` sobre `/health`), los límites de recursos y la estrategia de rolling update (`maxUnavailable: 0`, `maxSurge: 1`).
- **Service** de tipo ClusterIP que reparte las peticiones entre los pods.

El Deployment lleva una anotación con el hash del ConfigMap. Si cambia la configuración, cambia el hash y Kubernetes reinicia los pods para que la tomen.

Para ver lo que genera Helm sin desplegar nada:

```bash
helm lint charts/abastecimiento -f charts/abastecimiento/values-dev.yaml
helm template abastecimiento-dev charts/abastecimiento -f charts/abastecimiento/values-dev.yaml
```

## ArgoCD

Hay dos aplicaciones de ArgoCD que apuntan al mismo chart con distinto archivo de valores:

- **abastecimiento-dev**: sincronización automática con `prune` y `selfHeal`. Cada cambio en Git se despliega solo, y si alguien modifica algo a mano en el clúster, ArgoCD lo devuelve a lo que dice Git. Esto es despliegue continuo (continuous deployment).
- **abastecimiento-prod**: sin sincronización automática. ArgoCD muestra el cambio pendiente y una persona decide cuándo darle Sync. Esto es entrega continua (continuous delivery), que es lo habitual antes de producción en empresas grandes.

Para pasar una versión a producción se copia en `values-prod.yaml` el tag que ya se probó en dev, se hace commit y se sincroniza en ArgoCD.

## Pipeline de CI/CD

Archivo: `.github/workflows/ci-cd.yaml`. Se dispara con cada push a `main` que toque `src/`, el `Dockerfile` o el propio pipeline. También se puede lanzar a mano desde la pestaña Actions.

| Etapa | Qué hace |
|---|---|
| 1. Compilar | `dotnet build` del proyecto |
| 2. Imagen | Calcula la versión, `docker build`, levanta el contenedor y prueba `/health`, `docker push` a Docker Hub |
| 3. GitOps | Escribe la versión en `values-dev.yaml` y hace commit a `main` |

El commit de la etapa 3 no vuelve a disparar el pipeline, por dos razones: solo cambia archivos de `charts/`, que no están en el filtro de rutas, y GitHub no encadena ejecuciones creadas con su propio token.

Configuración que necesita el repositorio en GitHub (Settings > Secrets and variables > Actions):

- Variable `DOCKERHUB_USERNAME`: el usuario de Docker Hub.
- Secreto `DOCKERHUB_TOKEN`: un token de acceso de Docker Hub con permiso de lectura y escritura.

## Decisiones de diseño

- **Versiones inmutables.** Cada ejecución genera un tag nuevo y nunca se usa `latest`. Si una versión falla, se vuelve a la anterior cambiando una línea en Git.
- **GitOps con modelo pull.** El clúster jala los cambios desde Git; el pipeline no necesita credenciales del clúster.
- **Una imagen, varios ambientes.** Lo que cambia entre dev y prod es configuración, no código.
- **Cero caída en los despliegues.** El rolling update no baja un pod hasta que el nuevo pasa el `readinessProbe`.
- **Prueba antes de publicar.** Si el contenedor no responde en el pipeline, la imagen no llega a Docker Hub.

## Qué mejoraría en una siguiente versión

- Pruebas unitarias y de integración en la etapa de compilación.
- Escaneo de vulnerabilidades de la imagen antes del push.
- Un Ingress para exponer el servicio sin `port-forward`.
- Persistencia real en base de datos.
- Métricas y trazas para observabilidad.

## Cómo probarlo

Con el clúster arriba y la aplicación sincronizada en ArgoCD:

```bash
kubectl get pods -n abastecimiento-dev
kubectl port-forward -n abastecimiento-dev svc/abastecimiento-dev 8080:80
curl http://localhost:8080/
curl http://localhost:8080/api/pedidos
```

Crear un pedido:

```bash
curl -X POST http://localhost:8080/api/pedidos \
  -H "Content-Type: application/json" \
  -d '{"tienda":"Tienda Norte","sku":"SKU-400812","descripcion":"Cable eléctrico 12 AWG x 100 m","cantidad":15}'
```

Para correr solo el contenedor, sin Kubernetes:

```bash
docker build -t abastecimiento-api:local .
docker run -d --name abastecimiento -p 8080:8080 -e AMBIENTE=local abastecimiento-api:local
curl http://localhost:8080/
```
