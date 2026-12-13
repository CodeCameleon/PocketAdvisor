# The hand-over to Argo CD: the root Application ("app of apps") and its project, from
# deploy/argocd/bootstrap. They are the only Argo CD objects that are not reconciled from Git,
# because something has to point Argo CD at the repository first. From here on, Argo CD keeps
# deploy/argocd/apps (the environments' project and Applications) in the state main describes.
#
# Only after Argo CD runs and the Secrets of every environment exist: an environment synced
# without its Secrets would start pods that cannot start.
locals {
  argocd_bootstrap_dir = "${path.module}/../../argocd/bootstrap"
}

resource "kubectl_manifest" "root_project" {
  count = var.bootstrap_root_application ? 1 : 0

  yaml_body         = file("${local.argocd_bootstrap_dir}/project.yaml")
  server_side_apply = true

  depends_on = [
    kubectl_manifest.argocd,
    kubectl_manifest.argocd_settings,
  ]
}

resource "kubectl_manifest" "root_application" {
  count = var.bootstrap_root_application ? 1 : 0

  yaml_body         = file("${local.argocd_bootstrap_dir}/root-app.yaml")
  server_side_apply = true

  depends_on = [
    kubectl_manifest.root_project,
    kubernetes_secret_v1.database,
    kubernetes_secret_v1.secure_store,
  ]
}
