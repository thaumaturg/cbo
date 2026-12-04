<script setup>
const links = [
  { label: "GitHub", icon: "pi pi-github", href: "https://github.com/thaumaturg/cbo" },
  { label: "LinkedIn", icon: "pi pi-linkedin", href: "https://www.linkedin.com/in/romans-kolpakovs" },
];
</script>

<template>
  <footer class="container mx-auto flex justify-center gap-5 px-4 py-6">
    <a
      v-for="link in links"
      :key="link.label"
      :href="link.href"
      target="_blank"
      rel="noopener noreferrer"
      :aria-label="link.label"
      v-tooltip.top="link.label"
      class="footer-link"
    >
      <span :class="link.icon" />
    </a>
  </footer>
</template>

<style scoped>
.footer-link {
  color: var(--p-text-muted-color);
  transition: color 0.2s;
}

.footer-link:hover,
.footer-link:focus-visible {
  color: var(--p-text-color);
}
</style>
