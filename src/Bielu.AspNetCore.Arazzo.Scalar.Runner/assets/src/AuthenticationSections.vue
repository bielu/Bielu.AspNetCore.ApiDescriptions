<script setup lang="ts">
import { AuthSelector } from '@scalar/api-client/blocks/scalar-auth-selector-block'
import {
  getSelectedSecurity,
  mergeSecurity,
} from '@scalar/workspace-store/request-example'
import { computed } from 'vue'

import {
  authNameOf,
  requirementsToOffer,
  securityOf,
  type SecuredSource,
} from './credentials'
import { workflowAuth } from './workflow-auth'

/**
 * Scalar's own **Authentication** section, one per source: on the page for all of them, and in the dialog of a run
 * for those it calls. Both show and change the same credentials.
 */
const props = defineProps<{
  sources: SecuredSource[]
  options?: Record<string, any>
  /** Always open, as in Scalar's introduction; otherwise it folds, as in its Test Request. */
  isStatic?: boolean
  /** The classes of each section's box. */
  sectionClass?: string
}>()

const authentication = computed(() => props.options?.authentication)
const documentType = (source: Record<string, any>) =>
  source.asyncapi ? ('asyncapi' as const) : ('openapi' as const)

/** Set up once per source, not with every key typed: the section reports to the bus. */
const secured = computed(() =>
  props.sources.flatMap((source) => {
    const { name, document } = source
    const { schemes, requirements } = securityOf(document)
    return Object.keys(schemes).length
      ? [
          {
            name,
            document,
            source,
            schemes,
            requirements,
            eventBus: workflowAuth.eventBusFor(document),
          },
        ]
      : []
  }),
)

const sections = computed(() =>
  secured.value.map(({ source: called, ...source }) => {
    const documentName = authNameOf(source.document)
    const { auth } = workflowAuth
    const securitySchemes = mergeSecurity(
      source.schemes,
      authentication.value?.securitySchemes,
      auth,
      documentName,
      props.options?.oauth2RedirectUri,
    )
    return {
      ...source,
      securitySchemes,
      selected: getSelectedSecurity(
        auth.getAuthSelectedSchemas({ type: 'document', documentName }),
        undefined,
        requirementsToOffer(called, securitySchemes),
        securitySchemes,
        authentication.value?.preferredSecurityScheme,
      ),
    }
  }),
)

const environment = { color: '#FFFFFF', variables: [] }
</script>

<template>
  <div
    v-for="section in sections"
    :key="section.name"
    :class="sectionClass"
    :data-source="section.name">
    <AuthSelector
      :allowedSecuritySchemes="authentication?.allowedSecuritySchemes"
      :canDeleteSchemes="false"
      :documentType="documentType(section.document)"
      :environment="environment"
      :eventBus="section.eventBus"
      :heading="false"
      hideSingleRequiredScheme
      :isStatic="isStatic"
      :meta="{ type: 'document' }"
      :options="{
        oauth2RedirectUri: options?.oauth2RedirectUri,
        customFetch: options?.customFetch,
      }"
      :proxyUrl="options?.proxyUrl ?? ''"
      :securityRequirements="section.requirements"
      :securitySchemes="section.securitySchemes"
      :selectedSecurity="section.selected"
      :server="section.document.servers?.[0] ?? null"
      :title="`Authentication · ${section.name}`" />
  </div>
</template>
