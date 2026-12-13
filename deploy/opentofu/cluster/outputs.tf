output "kube_context" {
  description = "The kubectl context of the cluster, written into the kubeconfig file like kind create cluster does. The platform stack and the deploy scripts use it."
  value       = "kind-${kind_cluster.this.name}"
}

output "endpoint" {
  description = "The address of the Kubernetes API server, on the loopback interface of the host."
  value       = kind_cluster.this.endpoint
}

output "kubeconfig_path" {
  description = "The kubeconfig file the context was written to."
  value       = kind_cluster.this.kubeconfig_path
}
