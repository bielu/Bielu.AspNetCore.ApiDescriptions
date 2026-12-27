<script setup lang="ts">
import { computed } from 'vue'

import { normalizeArazzoDocument } from '@bielu/scalar-arazzo/helpers/normalize'
import { summarizeSources } from '@bielu/scalar-arazzo/helpers/target-spec'
import type { ArazzoDocument } from '@bielu/scalar-arazzo/types'

import AuthenticationSections from './AuthenticationSections.vue'
import { securityOf } from './credentials'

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
          const document = (documentName && documents[documentName]) as
            Record<string, any> | undefined
          return document && Object.keys(securityOf(document).schemes).length
            ? [{ name: source.name, document }]
            : []
        },
      )
    : []
})
</script>

<template>
  <section
    v-if="sources.length"
    aria-label="Authentication"
    class="ba-block ba-authentication">
    <AuthenticationSections
      isStatic
      :options="options"
      sectionClass="ba-authentication-source scalar-reference-intro-auth scalar-client introduction-card-item leading-normal"
      :sources="sources" />
  </section>
</template>
