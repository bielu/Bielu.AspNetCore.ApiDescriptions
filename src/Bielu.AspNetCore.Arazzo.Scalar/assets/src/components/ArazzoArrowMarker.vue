<script setup lang="ts">
/**
 * The arrowhead both Arazzo diagrams end their edges and messages with: an SVG `<marker>` for a `<defs>`, used as
 * `marker-end="url(#id)"`. `pathClass` colours it, since a marker does not inherit its line's colour.
 */
defineProps<{
  id: string
  pathClass: string
}>()
</script>

<template>
  <marker
    :id="id"
    markerHeight="8"
    markerWidth="8"
    orient="auto-start-reverse"
    refX="8"
    refY="4"
    viewBox="0 0 8 8">
    <path
      :class="pathClass"
      d="M0,0 L8,4 L0,8 z" />
  </marker>
</template>
