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

{{/*
The sa password from mssql.saPassword, checked against SQL Server's password policy: at least 8
characters, from at least three of uppercase letters, lowercase letters, digits and symbols. SQL Server
would otherwise refuse it on its first start and crash-loop. A password in mssql.existingSecret can't
be checked here: Argo CD renders the chart without the cluster.
*/}}
{{- define "inkycal.mssqlSaPassword" -}}
{{- $p := required "mssql.enabled needs mssql.saPassword or mssql.existingSecret" .Values.mssql.saPassword | toString -}}
{{- $kinds := 0 -}}
{{- range list "[A-Z]" "[a-z]" "[0-9]" "[^A-Za-z0-9]" -}}
{{- if regexMatch . $p }}{{ $kinds = add1 $kinds }}{{ end -}}
{{- end -}}
{{- if or (lt (len $p) 8) (gt (len $p) 128) (lt $kinds 3) -}}
{{- fail "mssql.saPassword does not meet SQL Server's password policy: 8 to 128 characters, from at least three of uppercase letters, lowercase letters, digits and symbols" -}}
{{- end -}}
{{- $p -}}
{{- end }}
