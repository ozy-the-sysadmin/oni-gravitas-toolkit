# InstantSandbox: in sandbox mode with Instant Build, the dig tool digs at once. Without the feature, it only marks
# the cell for a Duplicant to dig.
@option:InstantSandbox
Feature: Instant sandbox

  Scenario: Digging acts at once
    Given a lab
    And sandbox mode is on with Instant Build
    And a block of Sandstone in the lab
    When the player digs the block
    Then the block is gone
