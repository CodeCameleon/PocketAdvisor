# What every environment needs before Argo CD can deploy it, and what Argo CD may not create
# itself: its namespace and the two Secrets the chart refers to by name (README section 6.3).
# The Secrets never come from Git: the AppProject of the environments does not even allow
# Argo CD to manage the kind (deploy/argocd/apps/project.yaml).

locals {
  repo_root = "${path.module}/../../.."

  # The backend's own store, the same one docker-compose.yml mounts, unless an environment
  # names another one in var.secure_store_files.
  default_secure_store = {
    store = "${local.repo_root}/Backend/PocketAdvisor.WebApplication/secrets.bin"
    key   = "${local.repo_root}/Backend/PocketAdvisor.WebApplication/secrets.key"
  }
  secure_store_files = {
    for environment in var.environments : environment => lookup(var.secure_store_files, environment, local.default_secure_store)
  }

  common_labels = {
    "app.kubernetes.io/part-of"    = "pocketadvisor"
    "app.kubernetes.io/managed-by" = "opentofu"
  }
}

resource "kubernetes_namespace_v1" "environment" {
  for_each = toset(var.environments)

  metadata {
    name   = "pocketadvisor-${each.key}"
    labels = local.common_labels
  }

  lifecycle {
    # Deleting the namespace deletes the database of the environment with it, so removing an
    # environment from var.environments fails at plan time instead of being applied. Removing
    # an environment is a deliberate step (README section 9.5).
    prevent_destroy = true

    precondition {
      condition     = fileexists("${path.module}/../../environments/${each.key}/values.yaml")
      error_message = "There is no deploy/environments/${each.key}/values.yaml: ${each.key} is not an environment of the chart."
    }
  }
}

# The credentials of the PostgreSQL superuser. A changed password reaches the database only on
# its first start (the data directory keeps the old one), and a running API pod does not read a
# changed Secret: README section 9.5 describes the order of a rotation.
resource "kubernetes_secret_v1" "database" {
  for_each = kubernetes_namespace_v1.environment

  metadata {
    name      = "pocketadvisor-database"
    namespace = each.value.metadata[0].name
    labels    = local.common_labels
  }

  type = "Opaque"
  data = {
    username = var.database_credentials[each.key].username
    password = var.database_credentials[each.key].password
  }
}

# The SecureStore of the API: the encrypted store and its key, mounted as files. The contents are
# read at plan time, so replacing a file is a planned update of this Secret.
resource "kubernetes_secret_v1" "secure_store" {
  for_each = kubernetes_namespace_v1.environment

  metadata {
    name      = "pocketadvisor-secure-store"
    namespace = each.value.metadata[0].name
    labels    = local.common_labels
  }

  type = "Opaque"
  binary_data = {
    "secrets.bin" = sensitive(filebase64(local.secure_store_files[each.key].store))
    "secrets.key" = sensitive(filebase64(local.secure_store_files[each.key].key))
  }
}
