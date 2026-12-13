output "kube_context" {
  description = "The context every change of this stack was applied to."
  value       = local.kube_context
}

output "argocd_version" {
  description = "The Argo CD release installed in the argocd namespace."
  value       = local.argocd_release.version
}

output "environment_namespaces" {
  description = "The namespaces of the environments, with their two Secrets each."
  value       = [for namespace in kubernetes_namespace_v1.environment : namespace.metadata[0].name]
}

output "next_steps" {
  description = "What proves that the hand-over worked: the apply only shows that the objects exist."
  value       = <<-EOT
    bash deploy/scripts/wait-for-app.sh pocketadvisor-root
    bash deploy/scripts/wait-for-app.sh pocketadvisor-dev
    bash deploy/scripts/wait-for-app.sh pocketadvisor-staging
    kubectl --context ${local.kube_context} -n argocd port-forward service/argocd-server 8443:443
  EOT
}
