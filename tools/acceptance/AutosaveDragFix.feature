# AutosaveDragFix: an autosave that comes due while a mouse button is held waits until it is released, so the drag
# finishes. Without the feature the autosave cancels a press the game does not count as a drag yet: the dig or build
# area is lost.
# The autosave comes due in the frame the press starts (the case the game misses); the press is the harness's virtual
# mouse. For the player: a real mouse drag across an autosave.
@option:AutosaveDragFix
Feature: Autosave waits for drags

  Scenario: An autosave due during a dig waits for the mouse button
    Given a lab
    And a block of Sandstone in the lab
    When an autosave comes due while the player holds the Dig tool down on the block
    Then the block is marked for digging
    And the autosave is written after the drag
