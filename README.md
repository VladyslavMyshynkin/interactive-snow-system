# Interactive Snow System

An experimental real-time snow system for Unity 6,
designed to create dynamic snow coverage and
interactive surface deformation based on player
movement and terrain geometry.

## Demonstration

![Interactive Snow System](Media/snow-deformation.gif)

## Features

- Procedural snow mesh generation.
- Terrain-based snow coverage.
- Dynamic Level of Detail (LOD).
- Chunk-based geometry processing.
- Interactive snow deformation.
- Persistent snow trails during gameplay.
- Natural snow variation using Perlin noise.
- Smooth snow thickness transitions near slopes.
- Mesh caching and scheduled texture updates.

## Technologies

- C#
- Unity 6
- Shader Graph
- Git and GitHub

## How It Works

The terrain is divided into individual chunks.
Each chunk contains a procedurally generated
mesh that follows the terrain surface.

The mesh resolution changes depending on the
distance between the player and the chunk,
reducing the geometric complexity of distant areas.

Snow coverage is calculated using terrain slope
and procedural noise. An additional distance map
provides smooth snow thickness transitions
near steep surfaces.

Player movement is recorded in deformation
textures, allowing snow trails to remain visible
during gameplay.

## System Components

| Script | Description |
|---|---|
| SnowMeshGenerator.cs | Procedural mesh generation, chunk management and dynamic LOD |
| SnowCoverageMapGenerator.cs | Snow coverage based on terrain slope and noise |
| SnowPreThinMapGenerator.cs | Distance-based snow thickness transitions |
| SnowInteractor.cs | Player position and direction passed to the shader |
| PersistentSnowTrail.cs | Texture-based snow deformation and persistent trails |

## Technical Concepts

- Object-oriented programming
- Arrays, lists and dictionaries
- Procedural geometry generation
- Vector mathematics
- Perlin noise
- Distance transform
- Texture-based deformation
- Raycasting
- Mesh caching

## Installation

1. Download or clone the repository.
2. Copy the Scripts, Shaders, Materials and Prefabs
   folders into the Assets folder of a compatible
   Unity 6 project.
3. Add a Terrain and a player controller.
4. Place the Snow prefab into the scene.
5. Assign the required references in the Inspector.
6. Verify shader compatibility and external
   texture dependencies.
7. Enter Play Mode.

## Project Status

This repository contains an experimental snow
system rather than a complete standalone game.

Snow deformation persists during gameplay but
is not saved between application sessions.

Developed with AI-assisted programming and
iterative experimentation in Unity.

## Author

Vladyslav Myshynkin
