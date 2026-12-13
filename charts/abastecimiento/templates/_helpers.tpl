{{/*
Funciones reutilizables del chart: nombres y etiquetas.
Se definen una vez aquí y las usan todas las plantillas.
*/}}

{{/* Nombre corto del chart. */}}
{{- define "abastecimiento.name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/*
Nombre completo de los recursos. Con ArgoCD el release se llama como la
aplicación (abastecimiento-dev, abastecimiento-prod), así que ese es el nombre.
*/}}
{{- define "abastecimiento.fullname" -}}
{{- if .Values.fullnameOverride }}
{{- .Values.fullnameOverride | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- $name := default .Chart.Name .Values.nameOverride }}
{{- if contains $name .Release.Name }}
{{- .Release.Name | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- printf "%s-%s" .Release.Name $name | trunc 63 | trimSuffix "-" }}
{{- end }}
{{- end }}
{{- end }}

{{/* Etiquetas que identifican al pod. No deben cambiar entre versiones. */}}
{{- define "abastecimiento.selectorLabels" -}}
app.kubernetes.io/name: {{ include "abastecimiento.name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end }}

{{/* Etiquetas comunes para todos los recursos. */}}
{{- define "abastecimiento.labels" -}}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{ include "abastecimiento.selectorLabels" . }}
app.kubernetes.io/version: {{ .Values.image.tag | quote }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
ambiente: {{ .Values.config.ambiente }}
{{- end }}
