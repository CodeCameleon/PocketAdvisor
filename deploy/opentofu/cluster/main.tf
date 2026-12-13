# The local Kubernetes cluster of PocketAdvisor: one Kind node with the port mappings of the
# environments (README sections 6 and 9).
#
# The cluster is described once, in the Kind format, in deploy/kind/cluster.yaml, and read from
# there. CI creates its throwaway clusters from the same file (helm/kind-action), so the cluster
# of a developer machine and the clusters of CI cannot drift apart.

locals {
  kind_config_file = coalesce(var.kind_config_file, "${path.module}/../../kind/cluster.yaml")
  kind_config      = yamldecode(file(local.kind_config_file))

  # The fields of cluster.yaml that are translated into the kind_config block below. A field
  # that is not translated would be dropped without a word, and the cluster would differ from
  # the file, so the precondition rejects it instead: a new field is mapped here first.
  supported_cluster_fields = ["kind", "apiVersion", "name", "nodes"]
  supported_node_fields    = ["role", "image", "extraPortMappings"]
  supported_mapping_fields = ["containerPort", "hostPort", "listenAddress", "protocol"]

  unsupported_fields = concat(
    [for field in keys(local.kind_config) : field if !contains(local.supported_cluster_fields, field)],
    flatten([
      for node in local.kind_config.nodes : [
        for field in keys(node) : "nodes[].${field}" if !contains(local.supported_node_fields, field)
      ]
    ]),
    flatten([
      for node in local.kind_config.nodes : [
        for mapping in try(node.extraPortMappings, []) : [
          for field in keys(mapping) : "nodes[].extraPortMappings[].${field}" if !contains(local.supported_mapping_fields, field)
        ]
      ]
    ])
  )
}

resource "kind_cluster" "this" {
  name = local.kind_config.name
  # The apply only finishes when the node reports Ready, so the next stack can use it at once.
  wait_for_ready = true

  kind_config {
    kind        = local.kind_config.kind
    api_version = local.kind_config.apiVersion

    dynamic "node" {
      for_each = local.kind_config.nodes

      content {
        role = node.value.role
        # Pinned by digest in cluster.yaml: an image built for another kind release may not work.
        image = try(node.value.image, null)

        dynamic "extra_port_mappings" {
          for_each = try(node.value.extraPortMappings, [])

          content {
            container_port = extra_port_mappings.value.containerPort
            host_port      = extra_port_mappings.value.hostPort
            listen_address = try(extra_port_mappings.value.listenAddress, null)
            protocol       = try(extra_port_mappings.value.protocol, null)
          }
        }
      }
    }
  }

  lifecycle {
    # Every attribute of a Kind cluster can only be changed by creating a new cluster, and
    # deleting the cluster deletes the databases of every environment with it. So a plan that
    # would destroy or replace it (a new node image, a changed port mapping, a destroy) fails
    # here instead of being applied. Replacing the cluster is a deliberate step (README 9.5).
    prevent_destroy = true

    precondition {
      condition     = length(local.unsupported_fields) == 0
      error_message = "${local.kind_config_file} has fields this configuration does not translate: ${join(", ", local.unsupported_fields)}. Map them in deploy/opentofu/cluster/main.tf first."
    }
  }
}
