# Argo CD, installed into the argocd namespace from the upstream manifest of one pinned release,
# with the settings of deploy/argocd/install on top (README sections 7 and 9).
#
# The release is pinned three ways: its version, the commit its tag pointed to when it was
# reviewed (the download URL uses the commit, so a moved tag cannot change it) and the SHA-256 of
# the manifest. A manifest with another checksum fails the plan, before anything is applied.
# Upgrading Argo CD means changing these three values together, in a reviewed commit, and
# reading the plan: it lists every object of the new release that changes.
locals {
  argocd_release = {
    version = "v3.6.6"
    commit  = "3d73af9026d331c8f939192cf76d7114dd39d8b7"
    sha256  = "5c6cc5d6f5ceb096106c593680ef0b99c49e70a0186bc8cd6f8c8ea868025d5e"
  }

  argocd_install_dir = "${path.module}/../../argocd/install"
  argocd_namespace   = yamldecode(file("${local.argocd_install_dir}/namespace.yaml"))
  argocd_settings    = yamldecode(file("${local.argocd_install_dir}/argocd-cm.yaml"))

  # The upstream manifest leaves the namespace of its namespaced objects to the command line.
  # These are the kinds in it that have no namespace.
  cluster_scoped_kinds = ["CustomResourceDefinition", "ClusterRole", "ClusterRoleBinding"]

  argocd_upstream = [
    for document in data.kubectl_file_documents.argocd_install.documents : yamldecode(document)
    if yamldecode(document) != null
  ]

  # The upstream argocd-cm, with the data of deploy/argocd/install/argocd-cm.yaml merged into
  # it, the same way the strategic merge patch of kustomize did.
  argocd_upstream_settings = one([
    for object in local.argocd_upstream : object
    if "${object.kind}/${object.metadata.name}" == local.argocd_settings_key
  ])
  argocd_settings_key = "ConfigMap/${local.argocd_settings.metadata.name}"

  # Every other upstream object, keyed by kind and name (unique in the manifest), as the YAML to
  # apply: the namespaced ones in the argocd namespace.
  argocd_manifests = merge(
    {
      for object in local.argocd_upstream : "${object.kind}/${object.metadata.name}" => yamlencode(object)
      if contains(local.cluster_scoped_kinds, object.kind)
    },
    {
      for object in local.argocd_upstream : "${object.kind}/${object.metadata.name}" => yamlencode(merge(object, {
        metadata = merge(object.metadata, { namespace = local.argocd_namespace.metadata.name })
      }))
      if !contains(local.cluster_scoped_kinds, object.kind) && "${object.kind}/${object.metadata.name}" != local.argocd_settings_key
    }
  )
}

data "http" "argocd_install" {
  url = "https://raw.githubusercontent.com/argoproj/argo-cd/${local.argocd_release.commit}/manifests/install.yaml"

  lifecycle {
    postcondition {
      condition     = self.status_code == 200 && sha256(self.response_body) == local.argocd_release.sha256
      error_message = "The Argo CD ${local.argocd_release.version} manifest at ${self.url} does not have the reviewed SHA-256 ${local.argocd_release.sha256}. Nothing was applied."
    }
  }
}

# One YAML document per object. Read only after the postcondition above passed.
data "kubectl_file_documents" "argocd_install" {
  content = data.http.argocd_install.response_body
}

resource "kubectl_manifest" "argocd_namespace" {
  yaml_body         = file("${local.argocd_install_dir}/namespace.yaml")
  server_side_apply = true
}

# Server-side apply, because the CustomResourceDefinitions are too large for the last-applied
# annotation of client-side apply. force_conflicts takes over the fields of an installation that
# was applied by another field manager before (the earlier install script).
# wait_for_rollout: a Deployment or StatefulSet is only created or updated once its rollout has
# finished, so the apply ends with every Argo CD component running, before an Application exists.
resource "kubectl_manifest" "argocd" {
  for_each = local.argocd_manifests

  yaml_body         = each.value
  server_side_apply = true
  force_conflicts   = true
  wait_for_rollout  = true

  depends_on = [kubectl_manifest.argocd_namespace]
}

resource "kubectl_manifest" "argocd_settings" {
  yaml_body = yamlencode(merge(local.argocd_upstream_settings, {
    metadata = merge(local.argocd_upstream_settings.metadata, { namespace = local.argocd_namespace.metadata.name })
    data     = merge(try(local.argocd_upstream_settings.data, {}), local.argocd_settings.data)
  }))
  server_side_apply = true
  force_conflicts   = true

  depends_on = [kubectl_manifest.argocd_namespace]
}
