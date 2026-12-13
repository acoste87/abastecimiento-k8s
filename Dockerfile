# Imagen del microservicio abastecimiento-api.
# Se construye en dos etapas: una para compilar y otra, más liviana, para ejecutar.
# Así la imagen final no lleva el SDK ni el código fuente, solo lo publicado.

# ---------- Etapa 1: compilar ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Primero copiamos solo el .csproj y restauramos dependencias.
# Si el código cambia pero el .csproj no, Docker reutiliza esta capa y el build es más rápido.
COPY src/Abastecimiento.Api/Abastecimiento.Api.csproj src/Abastecimiento.Api/
RUN dotnet restore src/Abastecimiento.Api/Abastecimiento.Api.csproj

# Ahora sí el resto del código, y publicamos en modo Release.
COPY src/ src/
RUN dotnet publish src/Abastecimiento.Api/Abastecimiento.Api.csproj \
    -c Release -o /app/publish --no-restore

# ---------- Etapa 2: ejecutar ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# La aplicación escucha en el puerto 8080 dentro del contenedor.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# La imagen oficial trae un usuario sin privilegios; no corremos como root.
USER $APP_UID

ENTRYPOINT ["dotnet", "Abastecimiento.Api.dll"]
