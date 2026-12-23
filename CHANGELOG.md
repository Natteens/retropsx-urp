# [3.2.0](https://github.com/Natteens/retropsx-urp/compare/v3.1.0...v3.2.0) (2026-12-23)


### Features

* support Forward+ and additional light shadows in RetroPSX/Unlit ([#2](https://github.com/Natteens/retropsx-urp/issues/2)) ([a8b6961](https://github.com/Natteens/retropsx-urp/commit/a8b6961146ab5dbfecdfc2fd696b49c708510960))

# [3.1.0](https://github.com/Natteens/retropsx-urp/compare/v3.0.2...v3.1.0) (2026-12-22)


### Features

* add a radial burst to smoke disturbers ([56fdb61](https://github.com/Natteens/retropsx-urp/commit/56fdb61c7b08e6b4c4812fcea48bf9d7978dc89c))

## [3.0.2](https://github.com/Natteens/retropsx-urp/compare/v3.0.1...v3.0.2) (2026-12-22)


### Bug Fixes

* make Unlit compile with Screen Space Shadows and snap vertices in camera stacks ([3b30a10](https://github.com/Natteens/retropsx-urp/commit/3b30a10f2817b6b9ec588441800094631e14a7dd))

## [3.0.1](https://github.com/Natteens/retropsx-urp/compare/v3.0.0...v3.0.1) (2026-12-22)


### Bug Fixes

* **shaders:** compile RetroPSX/Lit and the volumetric raymarch on URP 17.6 ([8bf852d](https://github.com/Natteens/retropsx-urp/commit/8bf852d1348ce23388388bb340e283038267b196)), closes [#1](https://github.com/Natteens/retropsx-urp/issues/1)

# [3.0.0](https://github.com/Natteens/retropsx-urp/compare/v2.3.1...v3.0.0) (2026-12-22)


* feat!: fluid volumetric smoke, stylized global fog and smooth upsample ([8430f3b](https://github.com/Natteens/retropsx-urp/commit/8430f3b5bbc9f09548e88547fb36fdd922e59052))


### BREAKING CHANGES

* RetroLocalFogVolume and RetroFogObstacle are replaced by RetroSmokeVolume and RetroSmokeDisturber. RetroPSXLocalFog.hlsl is removed in favor of RetroPSXSmoke.hlsl. RetroFogProfile no longer has motionReaction, obstacleReaction and recovery.

## [2.3.1](https://github.com/Natteens/retropsx-urp/compare/v2.3.0...v2.3.1) (2026-12-15)


### Bug Fixes

* never present uncleared color while post or atmosphere shaders compile ([868e1de](https://github.com/Natteens/retropsx-urp/commit/868e1de7469f017b23c33bd0f94904ac4bf38d8c))

# [2.3.0](https://github.com/Natteens/retropsx-urp/compare/v2.2.2...v2.3.0) (2026-12-14)


### Features

* runtime control of every Retro PSX setting through RetroPSXRuntime ([4154561](https://github.com/Natteens/retropsx-urp/commit/41545616da593ee29df3e059f3e8bf51770040e3))

## [2.2.2](https://github.com/Natteens/retropsx-urp/compare/v2.2.1...v2.2.2) (2026-12-14)


### Bug Fixes

* steady 3D fog, configurable CRT, runtime accessibility and responsive beams ([7355efd](https://github.com/Natteens/retropsx-urp/commit/7355efd400e70e45352b0b3ab5d80084ae5adf0f))

## [2.2.1](https://github.com/Natteens/retropsx-urp/compare/v2.2.0...v2.2.1) (2026-12-14)


### Bug Fixes

* make raster presets, CRT display and palette selection work ([92ba8ab](https://github.com/Natteens/retropsx-urp/commit/92ba8abbf0189e063bca312abff1537718063177))

# [2.2.0](https://github.com/Natteens/retropsx-urp/compare/v2.1.1...v2.2.0) (2026-12-14)


### Features

* add Retro PSX Editor window, nested profiles and interactive local fog ([8467b5d](https://github.com/Natteens/retropsx-urp/commit/8467b5de792135dd9765bef36af27b29c4edf0f6))

## [2.1.1](https://github.com/Natteens/retropsx-urp/compare/v2.1.0...v2.1.1) (2026-12-14)


### Bug Fixes

* **atmosphere:** stable fog, fogged decals, organic local fog and filled light cones ([880dcaf](https://github.com/Natteens/retropsx-urp/commit/880dcaf7b403e009252c4220426c4551acf95e9a))

# [2.1.0](https://github.com/Natteens/retropsx-urp/compare/v2.0.4...v2.1.0) (2026-12-14)


### Features

* **atmosphere:** unify volumetric lights, add 3D fog, local fog volumes, and Burst culling ([65f89c1](https://github.com/Natteens/retropsx-urp/commit/65f89c1712848b210327f524dcebffe33cbc71cd))

## [2.0.4](https://github.com/Natteens/retropsx-urp/compare/v2.0.3...v2.0.4) (2026-12-10)


### Bug Fixes

* **fog:** skip background depth in the whole-frame fog ([433988f](https://github.com/Natteens/retropsx-urp/commit/433988f1b80e6746088ee5887fed4850b3211172))
* **volumetrics:** stack-aware camera policy, ambient in shadow and Unity 6.7 statics ([f4a18e6](https://github.com/Natteens/retropsx-urp/commit/f4a18e6b14c2cd9fb399446abe1968dbbcf1199a))

## [2.0.3](https://github.com/Natteens/retropsx-urp/compare/v2.0.2...v2.0.3) (2026-12-09)


### Bug Fixes

* **shaders:** rebuild RetroPSX/Lit on URP 17.7 and drop redefined shadow globals ([15c66f7](https://github.com/Natteens/retropsx-urp/commit/15c66f7821bf5ad0ae3f977047c9f55d90ea7d20))

## [2.0.2](https://github.com/Natteens/retropsx-urp/compare/v2.0.1...v2.0.2) (2026-12-01)


### Bug Fixes

* **shaders:** use a single exit where DX12 reports uninitialized results ([26d7e56](https://github.com/Natteens/retropsx-urp/commit/26d7e5651f155fd44c4ce7bfb3fa6bbc7f952dd5))

## [2.0.1](https://github.com/Natteens/retropsx-urp/compare/v2.0.0...v2.0.1) (2026-11-25)


### Bug Fixes

* **post:** run the retro post after URP post-processing ([329e93c](https://github.com/Natteens/retropsx-urp/commit/329e93c3bcd6cb1a6a8d8524fea6bc416fe64fec))

# [2.0.0](https://github.com/Natteens/retropsx-urp/compare/v1.2.1...v2.0.0) (2026-11-25)


* feat(lit)!: rebuild RetroPSX/Lit on top of URP Lit ([49915b2](https://github.com/Natteens/retropsx-urp/commit/49915b21f13ba75a3fd60e098bf4f9b01bc68b91))


### BREAKING CHANGES

* the old Lit-only properties (shading mode, texture
modulation, overbright, lighting mode, affine, material dither, fog
participation, transparency mode) are gone; Lit materials now use URP's
surface options. Requires Unity 6000.6 / URP 17.6.

## [1.2.1](https://github.com/Natteens/retropsx-urp/compare/v1.2.0...v1.2.1) (2026-11-13)


### Bug Fixes

* refine artistic color dithering and inspector layout ([47d9cef](https://github.com/Natteens/retropsx-urp/commit/47d9cefd02d37c543a3ca7943036995a596b434d))

# [1.2.0](https://github.com/Natteens/retropsx-urp/compare/v1.1.7...v1.2.0) (2026-11-12)


### Bug Fixes

* remove volumetric horizon bands and refine stylized lighting [skip ci] ([24d51fa](https://github.com/Natteens/retropsx-urp/commit/24d51fa65b0c984e8ed198e7042caa84afc87886))


### Features

* add artistic posterization and custom palette mapping ([d54bcb4](https://github.com/Natteens/retropsx-urp/commit/d54bcb4f52124812fab04208a2c9d4e49510dc86))
* add directional sun shafts independent of atmospheric density [skip ci] ([bb43f2d](https://github.com/Natteens/retropsx-urp/commit/bb43f2d5430efaff49d1eb1ea4ca94bf803c0a07))
* add stylized volumetric shafts [skip ci] ([6d8698c](https://github.com/Natteens/retropsx-urp/commit/6d8698c92d684b3917ad8f14fd8b6a5fe4fd383a))
* polish PSX volumetric lighting [skip ci] ([0721d5c](https://github.com/Natteens/retropsx-urp/commit/0721d5c485f5a33fd84d4a18df219221c2a756cc))

## [1.1.7](https://github.com/Natteens/retropsx-urp/compare/v1.1.6...v1.1.7) (2026-09-05)


### Bug Fixes

* reject background volumetrics at foreground silhouettes ([1aa4916](https://github.com/Natteens/retropsx-urp/commit/1aa4916744954813e9dce81ccbb8281afa400d21))

## [1.1.6](https://github.com/Natteens/retropsx-urp/compare/v1.1.5...v1.1.6) (2026-09-05)


### Bug Fixes

* keep CRT sampling inside transparent silhouettes ([da04d7b](https://github.com/Natteens/retropsx-urp/commit/da04d7b934336d35bbeeb1614f30705124ded39b))

## [1.1.5](https://github.com/Natteens/retropsx-urp/compare/v1.1.4...v1.1.5) (2026-09-05)


### Bug Fixes

* prevent transparent RenderTexture edge halos ([6ab1d9e](https://github.com/Natteens/retropsx-urp/commit/6ab1d9eedee0f8ef3984c8ffe674718c3a93c52c))

## [1.1.4](https://github.com/Natteens/retropsx-urp/compare/v1.1.3...v1.1.4) (2026-09-05)


### Bug Fixes

* apply RetroPSX pipeline to RenderTexture cameras ([d4d4539](https://github.com/Natteens/retropsx-urp/commit/d4d45395dd3f1de085d0a5e7be05d26abc667eb9))

## [1.1.3](https://github.com/Natteens/retropsx-urp/compare/v1.1.2...v1.1.3) (2026-09-04)


### Bug Fixes

* Harden volumetric shadow sampling path ([deca9d0](https://github.com/Natteens/retropsx-urp/commit/deca9d002b2c335be3f82cea6bfccdf394f8322b))

## [1.1.2](https://github.com/Natteens/retropsx-urp/compare/v1.1.1...v1.1.2) (2026-09-04)


### Bug Fixes

* stabilize player rendering and offscreen cameras ([384de2d](https://github.com/Natteens/retropsx-urp/commit/384de2d186e801e351690b41d1162931f7b53131))

## [1.1.1](https://github.com/Natteens/retropsx-urp/compare/v1.1.0...v1.1.1) (2026-09-04)


### Bug Fixes

* transparency ([0fd7c55](https://github.com/Natteens/retropsx-urp/commit/0fd7c5558cf0f0ae366f091ccc9cdb76db8e3994))

# [1.1.0](https://github.com/Natteens/retropsx-urp/compare/v1.0.0...v1.1.0) (2026-08-29)


### Features

* preserve native UI rendering ([eb36bee](https://github.com/Natteens/retropsx-urp/commit/eb36bee9bd25e778099b6ae4005e0cedebeb172c))

# [1.0.0](https://github.com/Natteens/retropsx-urp/compare/v0.1.1...v1.0.0) (2026-08-29)


* feat!: rebuild RetroPSX rendering pipeline ([cb4fd97](https://github.com/Natteens/retropsx-urp/commit/cb4fd97763f2858d5c13cbdd305661f6bbc09bb8))


### BREAKING CHANGES

* removes the previous CRT, dithering, fog, pixelation, controller, Shader Graph, and legacy material APIs in favor of the new RetroPSX pipeline architecture.

# Changelog

Notable changes to RetroPSX-URP are documented here. The project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- Rebuilt the package as a coordinated, RenderGraph-first rendering pipeline.
- Replaced the legacy independent CRT, dithering, fog, pixelation, controller, Shader Graph, and subgraph implementations.

### Added

- Independent raster, geometry, color, lighting, fog, volumetric, display, debug, texture, and pattern profile types.
- Explicit Lit and Unlit PSX material shaders with integer viewport snapping, affine interpolation, vertex lighting, texture modulation, RGB quantization, ordered dithering, fog, and semi-transparency modes.
- Native and aspect-aware low-resolution resolve, point presentation, reduced-resolution raymarched volumetrics, modular CRT simulation, texture import tooling, debug views, and edit-mode tests.

## [0.1.1](https://github.com/Natteens/retropsx-urp/compare/v0.1.0...v0.1.1) - 2026-08-04

### Fixed

- Corrected the package identifier and requirements.
- Declared the URP dependency.
- Preserved UPM dependencies during automated releases.

## [0.1.0] - 2025-12-06

### Added

- Initial package structure, documentation, tests, and samples.
