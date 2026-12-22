# MoreRooms, strength of the bonuses: the "Room morale" and "Room work bonuses" settings scale what the new rooms give, at
# once for buildings in a room and Duplicants under a room's effect. The Gallery (two artworks, 12 to 64 tiles) gives 3
# morale on entering, the Mud Room (two wash stations and no toilet, 12 to 64 tiles) makes washing 25 % faster.
#
# Needs a restart to turn on, so these run in the launch started with every option on. In the control run, turned off in
# game, the lab stays a Miscellaneous Room and each scenario is blocked there. The lab's 50 tiles fit both rooms' 64.
@option:MoreRooms
Feature: Strength of the new rooms' bonuses

  Background:
    Given a lab of 12 by 7 cells

  Scenario: Doubled room morale reaches a Duplicant who is in a Gallery
    Given two finished Sculpting Block artworks in the lab
    And the lab has become a "Gallery"
    And a Duplicant in the lab
    Then the Duplicant gets 3 room morale from the "Gallery" within 60 seconds
    When the player sets the new rooms' morale to 200 %
    Then the Duplicant gets 6 room morale from the "Gallery" within 5 seconds

  Scenario: Doubled work bonuses make washing in a Mud Room faster still
    Given two finished Wash Basins in the lab
    And the lab has become a "Mud Room"
    Then washing at both Wash Basins is 25 % faster
    When the player sets the rooms' work bonuses to 200 %
    Then washing at both Wash Basins is 50 % faster
