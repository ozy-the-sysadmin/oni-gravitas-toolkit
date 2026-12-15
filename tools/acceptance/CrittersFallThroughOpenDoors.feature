# CrittersFallThroughOpenDoors: a door set to Open is no longer ground for critters, so a critter standing on it falls
# through. Without the feature the top of a door is a floor for critters whatever its state. The critter is penned in
# by granite on both sides up to the ceiling: a walker on top of a 1-wide door otherwise walks off its edge to the
# floor, with or without the feature, or jumps up to two cells onto anything beside it. A Duplicant does the door's
# errand that sets it to Open (from the floor beside the door, under the pen).
@option:CrittersFallThroughOpenDoors
Feature: Critters fall through open doors

  Scenario: A critter on a door set to Open falls through
    Given a lab
    And a finished Pneumatic Door in the middle of the lab
    And a Hatch is penned in on top of the Pneumatic Door
    And a Duplicant in the lab
    When the player sets the Pneumatic Door to Open
    Then the Hatch falls through the Pneumatic Door within 30 seconds
