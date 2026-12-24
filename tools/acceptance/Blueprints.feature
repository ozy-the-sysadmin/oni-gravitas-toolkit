# Blueprints: an area of the colony captured into a blueprint file, and a blueprint placed as the game's own build
# orders (mirrored with the rotate key, blocked parts left out, dig orders for its open space when asked, its saved
# building settings given to the finished buildings, one material swapped for another). Without the feature there is no
# capture tool, no viewer and no placement: nothing is written and nothing is ordered.
# Every scenario works in a blueprint library of its own, a folder of the harness's run deleted afterwards.
# For the player: the selector, the viewer, the placement ghost, real mouse and keys.
@option:Blueprints
Feature: Blueprints

  Background:
    Given a lab
    And an empty blueprint library

  Rule: Capture saves an area as a blueprint file

    Scenario: A captured area is saved as a blueprint file
      Given a finished Storage Bin in the lab
      And a finished Ration Box in the lab
      When the player captures the lab with the Blueprints tool and saves it as "Lab copy"
      Then the blueprint file "Lab copy" holds a Storage Bin
      And the blueprint file "Lab copy" holds a Ration Box

  Rule: A blueprint can be edited without touching the colony

    Scenario: A blueprint is edited in a room of its own, and the colony is as it was
      Given a blueprint "Bin and ladders" of 5 by 2 cells in the library:
        | part        | x | y | material  |
        | Ladder      | 0 | 0 | Sandstone |
        | Ladder      | 1 | 0 | Sandstone |
        | Storage Bin | 4 | 0 | Sandstone |
      When the player opens the blueprint "Bin and ladders" in the edit room
      And the player drags the room's Remove tool from cell 0, 0 to cell 1, 1
      And the player saves the edit room
      Then the blueprint file "Bin and ladders" is 1 by 2 cells and holds only a Storage Bin
      And the colony is shown again and nothing of the room is left

    # Without Spaced Out the game's map has no free space for a room: the drawing is edited, parts can only be removed.
    @base-game
    Scenario: Base game: parts dragged over in edit mode leave the blueprint
      Given a blueprint "Bin and ladders" of 5 by 2 cells in the library:
        | part        | x | y | material  |
        | Ladder      | 0 | 0 | Sandstone |
        | Ladder      | 1 | 0 | Sandstone |
        | Storage Bin | 4 | 0 | Sandstone |
      When the player opens the blueprint "Bin and ladders", presses Edit, drags from cell 0, 0 to cell 1, 1 and saves
      Then the blueprint file "Bin and ladders" is 1 by 2 cells and holds only a Storage Bin

  Rule: Placing a blueprint makes build orders for its parts

    Scenario: Placing a blueprint orders its parts
      Given a blueprint "Two bins" of 4 by 2 cells in the library:
        | part        | x | y | material  |
        | Storage Bin | 0 | 0 | Sandstone |
        | Storage Bin | 3 | 0 | Sandstone |
      When the player places the blueprint "Two bins" at 2 cells along the lab floor
      Then a Storage Bin construction order stands 2 cells along the lab floor
      And a Storage Bin construction order stands 5 cells along the lab floor

  Rule: Placement mirrors with the rotate key

    Scenario: The rotate key mirrors a blueprint while it is placed
      Given a blueprint "Bin on the left" of 4 by 2 cells in the library:
        | part        | x | y | material  |
        | Storage Bin | 0 | 0 | Sandstone |
      When the player places the blueprint "Bin on the left" at 2 cells along the lab floor, mirrored with the rotate key
      Then a Storage Bin construction order stands 5 cells along the lab floor
      And nothing is ordered 2 cells along the lab floor

  Rule: Blocked cells are not ordered; dig orders open space when asked

    Scenario: A part whose cells are taken is left out
      Given a finished Ration Box in the lab
      And a blueprint "Two bins" of 4 by 2 cells in the library:
        | part        | x | y | material  |
        | Storage Bin | 0 | 0 | Sandstone |
        | Storage Bin | 3 | 0 | Sandstone |
      When the player places the blueprint "Two bins" at 1 cell along the lab floor
      Then a Storage Bin construction order stands 4 cells along the lab floor
      And nothing is ordered on the Ration Box in the lab

    Scenario: Dig open space orders digs where the blueprint was open
      Given a block of Granite in the lab
      And a blueprint "Bin with room" of 3 by 2 cells in the library:
        | part        | x | y | material  |
        | Storage Bin | 2 | 0 | Sandstone |
      When the player places the blueprint "Bin with room" at 1 cell along the lab floor with Dig open space switched on
      Then the block is marked for digging
      And a Storage Bin construction order stands 3 cells along the lab floor

  Rule: Saved building settings are applied to the finished buildings

    Scenario: A Storage Bin built from a blueprint gets its saved capacity
      Given a blueprint "Small bin" of 1 by 2 cells in the library:
        | part        | x | y | material  | settings         |
        | Storage Bin | 0 | 0 | Sandstone | Capacity.max=500 |
      And 1000 kg of Sandstone on the lab floor
      And a Duplicant in the lab
      When the player places the blueprint "Small bin" at 6 cells along the lab floor
      Then the Storage Bin built 6 cells along the lab floor holds at most 500 kg within 4 minutes

  Rule: Material swap places the blueprint with another material

    Scenario: A material swapped in the Materials tab is the one ordered
      Given the colony has discovered the elements Sandstone and Granite
      And a blueprint "Sandstone bin" of 1 by 2 cells in the library:
        | part        | x | y | material  |
        | Storage Bin | 0 | 0 | Sandstone |
      When the player places the blueprint "Sandstone bin" at 6 cells along the lab floor with Sandstone swapped for Granite in its Materials tab
      Then a Storage Bin construction order of Granite stands 6 cells along the lab floor
