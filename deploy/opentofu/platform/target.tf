# Which cluster this plan acts on. A context in the kubeconfig can point to any cluster, and a
# plan against the wrong one would be correct for the wrong target. So before anything is
# planned, the nodes behind the context must be the nodes of the Kind cluster (Kind names them
# <cluster name>-control-plane, -worker, ...). This data source is read at every plan.
data "kubernetes_nodes" "target" {
  lifecycle {
    postcondition {
      condition     = length(self.nodes) > 0 && alltrue([for node in self.nodes : startswith(node.metadata[0].name, "${var.cluster_name}-")])
      error_message = "The context ${local.kube_context} does not point to the Kind cluster ${var.cluster_name}: its nodes are not named ${var.cluster_name}-*. Check the context before planning again."
    }
  }
}
