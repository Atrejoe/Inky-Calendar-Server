{{/*
Labels on every resource. Selectors use only the "app" and "component" labels the plain manifests
used, as a Deployment's or StatefulSet's selector can't change.
*/}}
{{- define "inkycal.labels" -}}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version | replace "+" "_" }}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- end }}

{{- define "inkycal.webImage" -}}
{{ .Values.web.image.repository }}:{{ .Values.web.image.tag | default .Chart.AppVersion }}
{{- end }}

{{/* Restricted pod security settings for a container running as user (the argument). */}}
{{- define "inkycal.containerSecurity" -}}
capabilities:
  drop:
  - ALL
seccompProfile:
  type: RuntimeDefault
allowPrivilegeEscalation: false
runAsNonRoot: true
runAsUser: {{ . }}
{{- end }}

{{- define "inkycal.mssqlSecretName" -}}
{{ .Values.mssql.existingSecret | default "mssql" }}
{{- end }}

{{- define "inkycal.mssqlSecretKey" -}}
{{ if .Values.mssql.existingSecret }}{{ .Values.mssql.existingSecretKey }}{{ else }}sa-password{{ end }}
{{- end }}

{{/* The Redis connection string: the chart's Redis, read/write split, when it is deployed. */}}
{{- define "inkycal.redisConnectionString" -}}
redis-master.{{ .Release.Namespace }}.svc.cluster.local:6379,redis-headless.{{ .Release.Namespace }}.svc.cluster.local:6379,abortConnect=false
{{- end }}
