{{/*
The name of the chart, used in the app.kubernetes.io/name label.
*/}}
{{- define "pocketadvisor.name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/*
The base name of every object. A release called "pocketadvisor" (the documented one)
gives "pocketadvisor-api", "pocketadvisor-web" and "pocketadvisor-db".
*/}}
{{- define "pocketadvisor.fullname" -}}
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

{{/*
The labels of every object. The component label is added per object.
*/}}
{{- define "pocketadvisor.labels" -}}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version | replace "+" "_" | trunc 63 | trimSuffix "-" }}
app.kubernetes.io/name: {{ include "pocketadvisor.name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/part-of: pocketadvisor
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- end }}

{{/*
The selector labels of one component. They never change between releases, because
the selector of a Deployment or StatefulSet is immutable.
Usage: include "pocketadvisor.selectorLabels" (dict "context" . "component" "api")
*/}}
{{- define "pocketadvisor.selectorLabels" -}}
app.kubernetes.io/name: {{ include "pocketadvisor.name" .context }}
app.kubernetes.io/instance: {{ .context.Release.Name }}
app.kubernetes.io/component: {{ .component }}
{{- end }}

{{/*
The tag an application image runs with: the component's own tag, else the shared
image.tag of the environment, else the appVersion of the chart.
Usage: include "pocketadvisor.appImageTag" (dict "context" . "image" .Values.api.image)
*/}}
{{- define "pocketadvisor.appImageTag" -}}
{{- .image.tag | default .context.Values.image.tag | default .context.Chart.AppVersion -}}
{{- end }}

{{/*
The full reference of an application image (API or web). A digest, when given, identifies
the exact content and wins over the tag, which is only a movable name.
Usage: include "pocketadvisor.appImage" (dict "context" . "image" .Values.api.image)
*/}}
{{- define "pocketadvisor.appImage" -}}
{{- if .image.digest -}}
{{- printf "%s@%s" .image.repository .image.digest -}}
{{- else -}}
{{- printf "%s:%s" .image.repository (include "pocketadvisor.appImageTag" .) -}}
{{- end -}}
{{- end }}

{{/*
The image of the database.
*/}}
{{- define "pocketadvisor.databaseImage" -}}
{{- $image := .Values.database.image -}}
{{- if $image.digest -}}
{{- printf "%s:%s@%s" $image.repository $image.tag $image.digest -}}
{{- else -}}
{{- printf "%s:%s" $image.repository $image.tag -}}
{{- end -}}
{{- end }}

{{/*
The security context of every container: no root, no privilege escalation, no Linux
capabilities, the default seccomp profile and a read-only root file system. The places
a process has to write to are mounted as emptyDir volumes by each workload.
*/}}
{{- define "pocketadvisor.containerSecurityContext" -}}
runAsNonRoot: true
allowPrivilegeEscalation: false
readOnlyRootFilesystem: true
capabilities:
  drop: ["ALL"]
seccompProfile:
  type: RuntimeDefault
{{- end }}

{{/*
The pull secrets of the application images, for a private registry such as GHCR.
*/}}
{{- define "pocketadvisor.imagePullSecrets" -}}
{{- with .Values.imagePullSecrets }}
imagePullSecrets:
  {{- range . }}
  - name: {{ . }}
  {{- end }}
{{- end }}
{{- end }}

{{/*
The termination grace period of the app pods. It must leave time for the process to shut
down after the drain, so a value not greater than rollout.drainSeconds is rejected.
*/}}
{{- define "pocketadvisor.terminationGracePeriodSeconds" -}}
{{- $grace := int .Values.rollout.terminationGracePeriodSeconds -}}
{{- if le $grace (int .Values.rollout.drainSeconds) -}}
{{- fail "rollout.terminationGracePeriodSeconds must be greater than rollout.drainSeconds" -}}
{{- end -}}
{{- $grace -}}
{{- end -}}

{{/*
The preStop hook that keeps a terminating app pod serving until the Service stops routing to
it. The native sleep action needs no shell, so it also works in the API image.
*/}}
{{- define "pocketadvisor.drainLifecycle" -}}
{{- if gt (int .Values.rollout.drainSeconds) 0 -}}
lifecycle:
  preStop:
    sleep:
      seconds: {{ int .Values.rollout.drainSeconds }}
{{- end -}}
{{- end -}}
