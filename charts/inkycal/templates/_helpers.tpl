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

{{- define "inkycal.mssqlBackupClaim" -}}
{{ .Values.mssql.backup.persistence.existingClaim | default "mssql-backup" }}
{{- end }}

{{/* The cache type, checked: Memory or Redis. */}}
{{- define "inkycal.cacheType" -}}
{{- $type := .Values.cache.type -}}
{{- if not (has $type (list "Memory" "Redis")) -}}
{{- fail (printf "cache.type must be Memory or Redis, not %q" $type) -}}
{{- end -}}
{{ $type }}
{{- end }}

{{/* "true" when an external Redis is given. */}}
{{- define "inkycal.redisExternal" -}}
{{- with .Values.cache.redis.external -}}
{{- if or .connectionString .existingSecret }}true{{ end -}}
{{- end -}}
{{- end }}

{{/* "true" when the chart deploys its own Redis: cache type Redis, and no external Redis. */}}
{{- define "inkycal.redisDeploy" -}}
{{- if and (eq (include "inkycal.cacheType" .) "Redis") (not (include "inkycal.redisExternal" .)) }}true{{ end -}}
{{- end }}

{{/* The connection string to the chart's own Redis: writes to the master, reads from any pod. */}}
{{- define "inkycal.redisConnectionString" -}}
redis-master.{{ .Release.Namespace }}.svc.cluster.local:6379,redis-headless.{{ .Release.Namespace }}.svc.cluster.local:6379,abortConnect=false
{{- end }}
