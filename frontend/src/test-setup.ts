import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

afterEach(cleanup)

// jsdom has no layout engine; Ant Design asks for these.
window.matchMedia ??= vi.fn().mockImplementation((query: string) => ({
  matches: false, media: query, addListener() {}, removeListener() {}, addEventListener() {}, removeEventListener() {},
}))
window.ResizeObserver ??= class { observe() {} unobserve() {} disconnect() {} }
