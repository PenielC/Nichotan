import '@testing-library/jest-dom/vitest'

// jsdom has no ResizeObserver, which the Radix checkbox uses inside a form.
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
}
