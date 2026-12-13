# Both providers act on the context of the Kind cluster, named explicitly, like every command of
# deploy/scripts: never on whatever cluster the current context happens to point to. The name of
# a context is only a label, so target.tf also checks which cluster is behind it.
locals {
  kube_context = "kind-${var.cluster_name}"
}

provider "kubernetes" {
  config_path    = var.kubeconfig_path
  config_context = local.kube_context
}

# apply_retry_count: a CustomResourceDefinition is accepted a moment before the API serves its
# kind, so the first object of a new kind can be rejected once right after the CRD was applied.
provider "kubectl" {
  config_path       = var.kubeconfig_path
  config_context    = local.kube_context
  load_config_file  = true
  apply_retry_count = 5
}
