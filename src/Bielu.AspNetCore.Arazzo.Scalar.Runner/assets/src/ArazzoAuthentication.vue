<script setup lang="ts">
import { AuthSelector } from '@scalar/api-client/blocks/scalar-auth-selector-block'
import {
  getSelectedSecurity,
  mergeSecurity,
} from '@scalar/workspace-store/request-example'
import { computed } from 'vue'

import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import { summarizeSources } from '@bielu/scalar-arazzo/helpers/target-spec'
import type { ArazzoDocument } from '@bielu/scalar-arazzo/types'

import { authNameOf, securityOf } from './credentials'
import { workflowAuth } from './workflow-auth'

/**
 * Scalar's own **Authentication** section, once for every source that declares security schemes: filled in before a
 * run, it goes for all the workflows. Scalar only renders it for the document being shown.
 */
const props = defineProps<{
  document?: ArazzoDocument
  /** Every loaded workspace document: the sources are among them. */
  documents?: Record<string, unknown>
  options?: Record<string, any>
}>()

/** The sources that are loaded. Like Scalar's own section, only where calls can be made. */
const sources = computed(() => {
  const arazzo = normalizeArazzoDocument(props.document)
  const documents = props.documents ?? {}
  return arazzo && !props.options?.hideTestRequestButton
    ? summarizeSources(arazzo, documents).flatMap(
        ({ source, documentName }) => {
          const loaded = documentName && documents[documentName]
          return loaded
            ? [{ name: source.name, document: loaded as Record<string, any> }]
            : []
        },
      )
    : []
})

const authentication = computed(() => props.options?.authentication)
const documentType = (source: Record<string, any>) =>
  source.asyncapi ? ('asyncapi' as const) : ('openapi' as const)

/** Set up once per source, not with every key typed: the section reports to the bus. */
const secured = computed(() =>
  sources.value.flatMap(({ name, document }) => {
    const { schemes, requirements } = securityOf(document)
    return Object.keys(schemes).length
      ? [
          {
            name,
            document,
            schemes,
            requirements,
            eventBus: workflowAuth.eventBusFor(document),
          },
        ]
      : []
  }),
)

const sections = computed(() =>
  secured.value.map((source) => {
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
        source.requirements,
        securitySchemes,
        authentication.value?.preferredSecurityScheme,
      ),
    }
  }),
)

const environment = { color: '#FFFFFF', variables: [] }
</script>

<template>
  <section
    v-if="sections.length"
    aria-label="Authentication"
    class="ba-block ba-authentication">
    <div
      v-for="section in sections"
      :key="section.name"
      class="ba-authentication-source scalar-reference-intro-auth scalar-client introduction-card-item leading-normal"
      :data-source="section.name">
      <AuthSelector
        :allowedSecuritySchemes="authentication?.allowedSecuritySchemes"
        :canDeleteSchemes="false"
        :documentType="documentType(section.document)"
        :environment="environment"
        :eventBus="section.eventBus"
        :heading="false"
        hideSingleRequiredScheme
        isStatic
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
  </section>
</template>
