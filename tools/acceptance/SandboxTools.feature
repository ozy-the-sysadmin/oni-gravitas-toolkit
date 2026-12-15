# SandboxTools: adds a "Destroy" row to the sandbox Destroy tool's settings (Everything, Elements, Items, Critters,
# Buildings, Plants, Pipes and wires, Natural backwall). With one kind chosen, the tool removes only that kind. Without
# the feature the Destroy tool wipes a cell completely: buildings, items, critters and the element.
# Not specified here: the Spawner's extra categories (artifacts, geysers, other items), a list a player reads.
@option:SandboxTools
Feature: Sandbox tool additions

  Scenario: The Destroy tool set to Buildings removes only the building
    Given a lab
    And sandbox mode is on with Instant Build
    And a finished Ladder in the lab
    And 10 kg of Sandstone lying at the Ladder
    When the player paints the sandbox Destroy tool, set to destroy only "Buildings", over the Ladder
    Then the Ladder has been destroyed
    And the Sandstone is left where it lay
